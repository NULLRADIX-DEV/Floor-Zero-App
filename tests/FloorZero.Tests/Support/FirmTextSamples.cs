using FloorZero.Core.Firm;

namespace FloorZero.Tests.Support;

public static class FirmTextSamples
{
    public const string CeoText = "Bau einen Befehl, der eine Spalte summiert.\n\n  \"Umlaute\" bleiben: äöüß & <Tag>";
    public const string Commit = "0123456789abcdef0123456789abcdef01234567";
    public const string Branch = "feature/fz-12-spalte-summieren";

    public static readonly Guid Device = Guid.NewGuid();

    public static IReadOnlyList<Person> People { get; } =
        [.. FirmTemplate.People.Select(person => new Person(Guid.NewGuid(), person.Role, person.Name, person.Model))];

    public static Topic Topic { get; } = new(Guid.NewGuid(), 3, "Spalten", With("cto").Id, Device, PlanGate.None);

    public static Project Shop { get; } =
        new(Guid.NewGuid(), "shop", "acme/shop", new Dictionary<Guid, string> { [Device] = @"C:\work\shop" });

    public static Person With(string role) => People.Single(person => person.Role == role);

    public static Order Work() => Create(12, OrderKind.Work, OrderPlace.Worktree, "Spalte summieren") with
    {
        PersonId = With("backend").Id,
        Branch = Branch,
        BaseBranch = "main",
    };

    public static Order Lead() => Create(11, OrderKind.Lead, OrderPlace.Empty, "Auswertung bauen") with { PersonId = With("dev-manager").Id };

    public static Order InFolder() => Create(13, OrderKind.Work, OrderPlace.Folder, "Bilder ordnen") with
    {
        Folder = @"C:\work\shop\images",
        Writable = [@"C:\work\shop\export", @"C:\work\shop\archive"],
    };

    public static Order InEmptyFolder() => Create(14, OrderKind.Work, OrderPlace.Empty, "Anbieter vergleichen");

    public static Order Reported() => Work() with { State = OrderState.InReview, Commit = Commit, PullRequest = 7, Proof = "42 Tests grün" };

    public static Order Review(ReviewCheck check) => Create(15, OrderKind.Review, OrderPlace.Worktree, "Prüfung zu Auftrag 12") with
    {
        Check = check,
        Commit = Commit,
        Branch = "review/fz-15",
    };

    public static OrderBriefing Briefing(Order order) => new(order, With("cto"), People, Shop, PlanMarkdown: null,
        order.Kind == OrderKind.Review ? Reported() : null, Earlier: []);

    public static Message Message(long number, MessageSender sender, string text, MessageTarget? target = null, string? role = null,
        bool forCeo = false) =>
        new(Guid.NewGuid(), number, target ?? MessageTarget.Topic(Topic.Id), sender, role is null ? null : With(role).Id, text, forCeo,
            DateTimeOffset.UnixEpoch, forCeo ? null : DateTimeOffset.UnixEpoch);

    private static Order Create(long number, OrderKind kind, OrderPlace place, string title) =>
        new(Guid.NewGuid(), number, Topic.Id, null, kind, place, Shop.Id, null, Device, With("allrounder").Id, With("cto").Id, title, CeoText,
            $"Einzelheiten zu {title}", OrderState.Running, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
}
