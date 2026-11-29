namespace HumanitarianPlatform.Application.Common;

/// <summary>Turns flag enums into lists of names for the API and back, reporting unknown names as field errors.</summary>
internal static class EnumFlags
{
    public static T Parse<T>(IEnumerable<string>? names, string field, IDictionary<string, string[]> errors) where T : struct, Enum
    {
        long value = 0;
        foreach (var name in names ?? Array.Empty<string>())
        {
            if (Enum.TryParse<T>(name, ignoreCase: true, out var flag) && Convert.ToInt64(flag) != 0)
                value |= Convert.ToInt64(flag);
            else
                errors[field] = new[] { $"'{name}' is not a known option." };
        }

        return (T)Enum.ToObject(typeof(T), value);
    }

    public static IReadOnlyList<string> Names<T>(T value) where T : struct, Enum
        => Enum.GetValues<T>()
            .Where(flag => Convert.ToInt64(flag) != 0 && value.HasFlag(flag))
            .Select(flag => flag.ToString())
            .ToList();
}
