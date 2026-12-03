namespace BookMyEvent.Api.Models;

public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Organiser = "Organiser";
    public const string Participant = "Participant";

    public const string OrganiserOrAdmin = Organiser + "," + SuperAdmin;

    public static readonly string[] All = { SuperAdmin, Organiser, Participant };
}
