namespace Car.Domain.Cars;

public enum CarStatus
{
    Draft = 0,
    Open = 1,
    Containment = 2,
    RootCauseAnalysis = 3,
    CorrectiveAction = 4,
    Verification = 5,
    Closed = 6,
    Cancelled = 7
}

public enum CarSource
{
    InternalAudit = 0,
    CustomerComplaint = 1,
    ProductionNonconformance = 2,
    Supplier = 3
}

public enum CarSeverity
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}
