using FloorZero.Core.Firm;

namespace FloorZero.Tests.Support;

internal sealed class FakeProjects(FakeFirm firm) : IProjects
{
    // By remote, the paths by device
    private readonly Dictionary<string, (Guid Id, string Name, string Remote, Dictionary<Guid, string> Paths)> _rows =
        new(StringComparer.OrdinalIgnoreCase);

    // Only inside a call
    internal void Require(Guid? id)
    {
        if (id is not null && _rows.Values.All(row => row.Id != id)) throw new FakeDbException("Unknown project.");
    }

    public Task ReplaceAsync(Guid deviceId, IReadOnlyList<ProjectPlace> places, CancellationToken ct) => firm.CallAsync((_, _) =>
    {
        foreach (var row in _rows.Values) row.Paths.Remove(deviceId);
        foreach (var place in places)
        {
            if (!_rows.TryGetValue(place.Remote, out var row))
                _rows.Add(place.Remote, row = (Guid.NewGuid(), place.Name, place.Remote, []));
            row.Paths[deviceId] = place.Path;
        }
    }, ct);

    public async Task<Project?> FindAsync(Guid id, CancellationToken ct) =>
        (await ListAsync(ct)).FirstOrDefault(project => project.Id == id);

    public async Task<IReadOnlyList<Project>> FindAsync(string nameOrRemote, CancellationToken ct) =>
        [.. (await ListAsync(ct)).Where(project => string.Equals(
            nameOrRemote.Contains('/') ? project.Remote : project.Name, nameOrRemote, StringComparison.OrdinalIgnoreCase))];

    public Task<IReadOnlyList<Project>> ListAsync(CancellationToken ct) => firm.CallAsync<IReadOnlyList<Project>>(
        (_, _) => [.. _rows.Values.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .Select(row => new Project(row.Id, row.Name, row.Remote, new Dictionary<Guid, string>(row.Paths)))],
        ct);
}
