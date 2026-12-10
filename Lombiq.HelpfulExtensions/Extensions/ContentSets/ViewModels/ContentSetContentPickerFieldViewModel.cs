using OrchardCore.ContentManagement.Metadata.Models;

namespace Lombiq.HelpfulExtensions.Extensions.ContentSets.ViewModels;

public class ContentSetContentPickerFieldViewModel : ContentSetPartViewModel
{
    public required ContentPartFieldDefinition PartFieldDefinition { get; set; }
}
