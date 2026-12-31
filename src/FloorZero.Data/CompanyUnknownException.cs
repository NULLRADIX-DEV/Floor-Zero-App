namespace FloorZero.Data;

public sealed class CompanyUnknownException()
    : Exception("The database holds several companies and not the one of this device. Run floorzero setup.");
