namespace FloorZero.Core.Firm;

public static class DeviceChoice
{
    public static Guid For(Guid here, IReadOnlyCollection<Guid> devicesWithProject, IReadOnlyDictionary<Guid, DateTimeOffset> seen) =>
        devicesWithProject.Count == 0 || devicesWithProject.Contains(here)
            ? here
            : devicesWithProject.MaxBy(device => seen.GetValueOrDefault(device));
}
