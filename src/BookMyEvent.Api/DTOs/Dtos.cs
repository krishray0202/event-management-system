using System.ComponentModel.DataAnnotations;
using BookMyEvent.Api.Models;

namespace BookMyEvent.Api.DTOs;

// ---------- Auth / Users ----------
public class RegisterRequest
{
    [Required(ErrorMessage = "Name is required"), StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be 2-100 characters")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Email is required"), EmailAddress(ErrorMessage = "Email is not valid"), StringLength(200)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Password is required"), StringLength(100, MinimumLength = 6, ErrorMessage = "Password must be at least 6 characters")]
    public string Password { get; set; } = "";

    /// <summary>Participant (default) or Organiser. SuperAdmin cannot be self-registered.</summary>
    public string Role { get; set; } = Roles.Participant;
}

public class LoginRequest
{
    [Required(ErrorMessage = "Email is required")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Password is required")]
    public string Password { get; set; } = "";
}

public class ChangeRoleRequest
{
    [Required]
    public string Role { get; set; } = "";
}

public class SetActiveRequest
{
    public bool IsActive { get; set; }
}

public record UserDto(int Id, string Name, string Email, string Role, bool IsActive);

public record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);

// ---------- Events ----------
public class EventRequest
{
    [Required(ErrorMessage = "Title is required"), StringLength(200)]
    public string Title { get; set; } = "";

    [StringLength(2000)]
    public string Description { get; set; } = "";

    [StringLength(50)]
    public string Category { get; set; } = "General";

    [Required(ErrorMessage = "Venue is required"), StringLength(200)]
    public string Venue { get; set; } = "";

    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }

    [Range(1, 100000, ErrorMessage = "Capacity must be between 1 and 100000")]
    public int Capacity { get; set; }

    [Range(0, 1000000, ErrorMessage = "Ticket price must be 0 or greater")]
    public decimal TicketPrice { get; set; }
}

public record EventDto(
    int Id,
    string Title,
    string Description,
    string Category,
    string Venue,
    DateTime StartDate,
    DateTime EndDate,
    int Capacity,
    decimal TicketPrice,
    int ConfirmedCount,
    int SeatsLeft,
    string Status,
    int OrganiserId,
    string OrganiserName);

// ---------- Bookings ----------
public class CreateBookingRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "EventId is required")]
    public int EventId { get; set; }
}

public record BookingDto(
    int Id,
    int EventId,
    string BookingCode,
    string EventTitle,
    string Category,
    string Venue,
    DateTime EventStart,
    decimal TicketPrice,
    string EventStatus,
    string Status,
    DateTime BookedAt,
    DateTime? CancelledAt);

public record ParticipantDto(
    int BookingId,
    string BookingCode,
    int UserId,
    string Name,
    string Email,
    string Status,
    DateTime BookedAt);

// ---------- Reports ----------
public record EventReportRow(
    int Id,
    string Title,
    string Category,
    string Status,
    DateTime StartDate,
    int Capacity,
    decimal TicketPrice,
    int Confirmed,
    int Cancelled,
    int SeatsLeft,
    double FillPercent);

public record ReportSummaryDto(
    int TotalEvents,
    int PublishedEvents,
    int DraftEvents,
    int CancelledEvents,
    int TotalConfirmedBookings,
    int TotalCancelledBookings,
    int? TotalUsers,
    List<EventReportRow> Events);

// ---------- AI ----------
public class AiDescriptionRequest
{
    [Required(ErrorMessage = "Title is required"), StringLength(200)]
    public string Title { get; set; } = "";

    [StringLength(200)]
    public string? Venue { get; set; }

    [StringLength(100)]
    public string? Audience { get; set; }
}

public class AiChatTurn
{
    /// <summary>"user" or "assistant".</summary>
    [StringLength(20)]
    public string Role { get; set; } = "user";

    [StringLength(500)]
    public string Text { get; set; } = "";
}

public class AiChatRequest
{
    [Required(ErrorMessage = "Message is required"), StringLength(500, ErrorMessage = "Message must be at most 500 characters")]
    public string Message { get; set; } = "";

    public List<AiChatTurn>? History { get; set; }
}

/// <summary>Source is "gemini" when the LLM answered, "offline" for the built-in fallback.</summary>
public record AiTextResponse(string Text, string Source);
