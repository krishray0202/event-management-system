using System.ComponentModel.DataAnnotations;

namespace BookMyEvent.Api.Models;

public enum BookingStatus
{
    Confirmed,
    Cancelled
}

public class Booking
{
    public int Id { get; set; }

    public int EventId { get; set; }
    public Event? Event { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    [MaxLength(20)]
    public string BookingCode { get; set; } = "";

    public BookingStatus Status { get; set; } = BookingStatus.Confirmed;

    public DateTime BookedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAt { get; set; }
}
