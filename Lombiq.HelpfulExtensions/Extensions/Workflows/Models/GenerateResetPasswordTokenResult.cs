namespace Lombiq.HelpfulExtensions.Extensions.Workflows.Models;

public class GenerateResetPasswordTokenResult
{
    public required string ResetPasswordToken { get; set; }
    public string? ResetPasswordUrl { get; set; }
}
