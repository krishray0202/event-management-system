using System.ComponentModel.DataAnnotations;

namespace BookMyEvent.Api.Models;

public enum EventStatus
{
    Draft,
    Published,
    Cancelled
}

public class Event
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = "";

    [MaxLength(2000)]
    public string Description { get; set; } = "";

    [Required, MaxLength(50)]
    public string Category { get; set; } = "General";

    [Required, MaxLength(200)]
    public string Venue { get; set; } = "";

    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }

    public int Capacity { get; set; }

    public decimal TicketPrice { get; set; }

    public EventStatus Status { get; set; } = EventStatus.Draft;

    public int OrganiserId { get; set; }
    public User? Organiser { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}
