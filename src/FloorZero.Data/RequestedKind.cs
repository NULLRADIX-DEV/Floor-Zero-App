using FloorZero.Core.Guarding;

namespace FloorZero.Data;

// Changed: the name stands with other content
public sealed record RequestedKind(StandingKind Kind, bool Changed);
