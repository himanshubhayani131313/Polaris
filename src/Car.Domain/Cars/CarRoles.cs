namespace Car.Domain.Cars;

public static class CarRoles
{
    public const string Initiator = "Car.Initiator";
    public const string Owner = "Car.Owner";
    public const string Approver = "Car.Approver";

    public static readonly IReadOnlyList<string> All = [Initiator, Owner, Approver];
}
