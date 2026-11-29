using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Application.Common;

/// <summary>New shelters and stock belong to the signed-in user's organisation (or the first one, for an administrator).</summary>
internal static class CurrentOrganisation
{
    public static async Task<Guid> ResolveAsync(IRepository<User> users, IRepository<Organisation> organisations,
        ICurrentUser currentUser, CancellationToken ct)
    {
        if (currentUser.UserId is { } userId)
        {
            var user = await users.GetByIdAsync(userId, ct);
            if (user?.OrganisationId is { } own) return own;
        }

        var any = (await organisations.ListAsync(null, ct)).FirstOrDefault();
        return any?.Id ?? throw new DomainException("There is no organisation to attach this to.");
    }
}
