namespace Matrimony.Domain.Staff;

/// <summary>
/// Things a Manager may be allowed to do. The Site Admin can always do all of them; for Managers each one is a
/// switch in the permission panel. Adding a new permission is one line here (it appears in the panel and is
/// checked with <c>[RequirePermission(...)]</c> on the endpoint).
/// </summary>
public static class StaffPermissions
{
    public const string HandleTickets = "handleTickets";
    public const string ViewFullProfiles = "viewFullProfiles";
    public const string AssignPlans = "assignPlans";
    public const string DownloadBiodata = "downloadBiodata";
    public const string ManageLists = "manageLists";
    public const string DeactivateMembers = "deactivateMembers";
    public const string ReviewReports = "reviewReports";

    /// <summary>Key, label for the panel, hint, and whether a Manager has it before the Admin changes anything.</summary>
    public static readonly IReadOnlyList<(string Key, string Label, string Hint, bool OnByDefault)> All =
    [
        (HandleTickets, "Handle support tickets", "See the ticket queue, reply, add internal notes, resolve tickets, apply approved number or date-of-birth changes.", true),
        (ViewFullProfiles, "View full profiles", "See contact details, date of birth and all photos of any member, ignoring plans and photo privacy.", true),
        (DeactivateMembers, "Deactivate / reactivate members", "Suspend a member (hides the profile and blocks sign-in) or bring them back.", true),
        (DownloadBiodata, "Download any biodata", "Download the biodata image of any member. Each download is recorded in the audit log.", true),
        (AssignPlans, "Assign plans and handle upgrades", "Change a member's plan and approve or reject upgrade requests.", false),
        (ManageLists, "Manage lists", "Edit castes, sub-castes, locations, stars and the other dropdown lists.", false),
        (ReviewReports, "Review reports", "See reports members filed against others and mark them reviewed or dismissed.", false),
    ];

    public static bool IsKnown(string key) => All.Any(p => p.Key == key);
}

/// <summary>One switch in the Manager permission panel. Rows are created on start-up for every known permission.</summary>
public class ManagerPermission
{
    public string Permission { get; set; } = "";
    public bool Enabled { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
