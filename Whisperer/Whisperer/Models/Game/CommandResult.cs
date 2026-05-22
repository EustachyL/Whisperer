namespace Whisperer.Models.Game;

public record CommandResult(bool Success, string? ViolationReason = null)
{
    public static CommandResult Ok => new(true);
    public static CommandResult Fail(string reason) => new(false, reason);
}
