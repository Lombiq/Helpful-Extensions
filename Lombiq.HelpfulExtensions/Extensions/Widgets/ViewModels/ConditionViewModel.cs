using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Localization;

namespace Lombiq.HelpfulExtensions.Extensions.Widgets.ViewModels;

public class ConditionViewModel
{
    public required LocalizedHtmlString Title { get; set; }
    public required LocalizedHtmlString Description { get; set; }
    public required IHtmlContent SummaryHint { get; set; }

    public void CopyTo(ConditionViewModel target)
    {
        target.Title = Title;
        target.Description = Description;
        target.SummaryHint = SummaryHint;
    }
}
