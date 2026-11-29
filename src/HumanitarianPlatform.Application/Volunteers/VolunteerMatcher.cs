using System.Numerics;
using HumanitarianPlatform.Application.Requests;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Volunteers;

public record VolunteerMatchDto(Guid VolunteerId, string FullName, int Score, string Rationale, double? DistanceKm,
    IReadOnlyList<string> MissingSkills);

/// <summary>
/// Suggests volunteers for a task, best first, with the reasons. A suggestion only: a coordinator decides.
/// Score out of 100: skills 60, availability 20, distance 20, minus 15 if the volunteer already has an active task.
/// Only verified volunteers who are taking assignments are considered.
/// </summary>
public static class VolunteerMatcher
{
    public static IReadOnlyList<VolunteerMatchDto> Rank(VolunteerTask task, IEnumerable<Volunteer> volunteers,
        ISet<Guid> busyVolunteerIds)
    {
        return volunteers
            .Where(v => v.IsActive && v.IsVerified)
            .Select(v => Score(task, v, busyVolunteerIds.Contains(v.Id)))
            .OrderByDescending(m => m.Score)
            .ThenBy(m => m.DistanceKm ?? double.MaxValue)
            .ToList();
    }

    private static VolunteerMatchDto Score(VolunteerTask task, Volunteer volunteer, bool busy)
    {
        var reasons = new List<string>();

        var required = BitOperations.PopCount((uint)task.RequiredSkills);
        var covered = BitOperations.PopCount((uint)(task.RequiredSkills & volunteer.Skills));
        var missing = Enum.GetValues<VolunteerSkills>()
            .Where(s => s != VolunteerSkills.None && task.RequiredSkills.HasFlag(s) && !volunteer.Skills.HasFlag(s))
            .Select(s => s.ToString()).ToList();
        var skillScore = required == 0 ? 60 : (int)Math.Round(60.0 * covered / required);
        reasons.Add(required == 0
            ? "No special skills are needed."
            : missing.Count == 0 ? $"Has all {required} required skills." : $"Has {covered} of {required} required skills.");

        int availabilityScore;
        if (task.DueAtUtc is { } due)
        {
            var day = ToWeekDay(due.DayOfWeek);
            var free = volunteer.AvailableDays.HasFlag(day);
            availabilityScore = free ? 20 : 0;
            reasons.Add(free ? $"Available on {day}." : $"Not usually available on {day}.");
        }
        else
        {
            availabilityScore = volunteer.AvailableDays == WeekDays.None ? 10 : 20;
        }

        double? distance = null;
        int distanceScore = 10;
        if (task.Latitude is { } tLat && task.Longitude is { } tLng && volunteer.Latitude is { } vLat && volunteer.Longitude is { } vLng)
        {
            distance = Math.Round(GeoMath.DistanceKm(tLat, tLng, vLat, vLng), 1);
            distanceScore = distance <= 5 ? 20 : distance <= 15 ? 14 : distance <= 30 ? 8 : 2;
            reasons.Add($"{distance} km away (straight line).");
        }

        var total = skillScore + availabilityScore + distanceScore;
        if (busy)
        {
            total -= 15;
            reasons.Add("Already has an active task.");
        }

        return new VolunteerMatchDto(volunteer.Id, volunteer.FullName, Math.Clamp(total, 0, 100), string.Join(" ", reasons),
            distance, missing);
    }

    private static WeekDays ToWeekDay(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => WeekDays.Monday,
        DayOfWeek.Tuesday => WeekDays.Tuesday,
        DayOfWeek.Wednesday => WeekDays.Wednesday,
        DayOfWeek.Thursday => WeekDays.Thursday,
        DayOfWeek.Friday => WeekDays.Friday,
        DayOfWeek.Saturday => WeekDays.Saturday,
        _ => WeekDays.Sunday
    };
}
