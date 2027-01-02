namespace RunnersDesk.Server.SignIn;

/// <summary>Something a signed-in person may do. Endpoints ask for a right and never for a task.</summary>
public enum Right
{
    /// <summary>Rename and disconnect devices and make a new code for joining.</summary>
    ManageDevices,

    /// <summary>See when the data was backed up last.</summary>
    SeeBackups,

    /// <summary>Make, download, copy and restore backups and change how long they are kept.</summary>
    ManageBackups,

    /// <summary>Invite, change and remove users.</summary>
    ManageUsers,

    /// <summary>See the events and what is prepared for them.</summary>
    SeeEvents,

    /// <summary>Create events, prepare them and change their races.</summary>
    ManageEvents,

    /// <summary>See who is registered for an event, with names but without contact data.</summary>
    SeeRegistrations,

    /// <summary>Add, change and remove registrations.</summary>
    ManageRegistrations,

    /// <summary>Take over times from a file.</summary>
    ManageTimes,

    /// <summary>See, add and change people in the file of runners, with their contact data.</summary>
    ManageRunners,

    /// <summary>Delete people from the file of runners, one by one or by tidying up.</summary>
    DeleteRunners,

    /// <summary>Give a person everything that is stored about them.</summary>
    ExportRunners,

    /// <summary>Join and rename the clubs the runners start for. This reaches the lists of all events, also of closed ones.</summary>
    ManageTeams,

    /// <summary>Change name, logo and colour of the club.</summary>
    ManageClub,

    /// <summary>Design certificates. Choosing one for printing needs <see cref="SeeRegistrations"/> only.</summary>
    ManageCertificates,

    /// <summary>Make, change and delete age classes of the club. Choosing them for an event needs <see cref="ManageEvents"/> only.</summary>
    ManageAgeClasses,
}

/// <summary>The tasks a person can have in the club, each a list of rights. The only place that connects the two.</summary>
/// <remarks>
/// For another task add a name and its rights here and a name with an explanation to the texts of the interface. The names
/// are stored with the users, so never rename one.
/// </remarks>
internal static class ClubTasks
{
    /// <summary>Runs the club in RunnersDesk and may do everything.</summary>
    public const string Administration = "Administration";

    /// <summary>Takes registrations, hands out race numbers and notes payments ("Meldestelle").</summary>
    public const string Registration = "Registration";

    /// <summary>Checks times and makes results and certificates ("Auswertung").</summary>
    public const string Results = "Results";

    // What belongs to a task but does not exist yet gets its right together with the feature.
    private static readonly Dictionary<string, Right[]> Rights = new(StringComparer.Ordinal)
    {
        [Registration] = [Right.ManageDevices, Right.SeeBackups, Right.SeeEvents, Right.SeeRegistrations, Right.ManageRegistrations, Right.ManageRunners],
        [Results] = [Right.ManageDevices, Right.SeeBackups, Right.SeeEvents, Right.SeeRegistrations, Right.ManageTimes],
        [Administration] = Enum.GetValues<Right>(),
    };

    /// <summary>Names of all tasks, in the order the interface shows them.</summary>
    public static IReadOnlyList<string> Names { get; } = [Registration, Results, Administration];

    /// <summary>All rights of a person.</summary>
    /// <param name="tasks">Names of the tasks. An unknown one, from a newer version, gives no right.</param>
    public static IReadOnlySet<Right> RightsOf(IEnumerable<string> tasks) =>
        tasks.SelectMany(t => Rights.GetValueOrDefault(t) ?? []).ToHashSet();
}
