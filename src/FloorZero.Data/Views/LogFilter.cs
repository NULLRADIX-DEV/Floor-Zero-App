using FloorZero.Core.Activity;

namespace FloorZero.Data.Views;

// Without a group, Details says whether the small steps are shown too
public sealed record LogFilter(LogGroup? Group = null, Guid? PersonId = null, IReadOnlyList<Guid>? People = null, bool Details = false);
