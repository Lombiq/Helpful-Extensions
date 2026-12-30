using System.ComponentModel.DataAnnotations;

namespace Lombiq.HelpfulExtensions.Extensions.Workflows.ViewModels;

public class GenerateResetPasswordTokenTaskViewModel
{
    [Required]
    public string UserExpression { get; set; } = string.Empty;
    public string? ResetPasswordTokenPropertyKey { get; set; }
    public string? ResetPasswordUrlPropertyKey { get; set; }
}
