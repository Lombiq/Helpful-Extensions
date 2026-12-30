using Microsoft.Extensions.Localization;
using OrchardCore.ContentManagement.Metadata.Models;
using OrchardCore.ContentManagement.Metadata.Settings;
using OrchardCore.ContentTypes.Editors;
using OrchardCore.DisplayManagement.Handlers;
using OrchardCore.DisplayManagement.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;

namespace Lombiq.HelpfulExtensions.Extensions.CodeGeneration;

public sealed class CodeGenerationDisplayDriver : ContentTypeDefinitionDisplayDriver
{
    private const int IndentationDepth = 4;
    private const string EmptyString = "\"\"";

    private readonly IStringLocalizer T;

    public CodeGenerationDisplayDriver(IStringLocalizer<CodeGenerationDisplayDriver> stringLocalizer) =>
        T = stringLocalizer;

    public override IDisplayResult Edit(ContentTypeDefinition model, BuildEditorContext context) =>
        Initialize<ContentTypeMigrationsViewModel>(
            "ContentTypeMigrations_Edit",
            viewModel => viewModel.MigrationCodeLazy = new Lazy<string>(() =>
            {
                var codeBuilder = new StringBuilder();

                // Building the code for the type.
                var name = model.Name;

                // This would be great in a Helpful Libraries extension method but unless we construct and manage an
                // StringBuilder.AppendInterpolatedStringHandler instance by hand (to be able to use pass on a
                // FormattableString received from here to StringBuilder.AppendLine(IFormatProvider? provider, ref
                // AppendInterpolatedStringHandler handler)) it won't work.
                codeBuilder.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"await _contentDefinitionManager.AlterTypeDefinitionAsync(\"{name}\", type => type");
                codeBuilder.AppendLine(CultureInfo.InvariantCulture, $"    .WithDisplayName(\"{model.DisplayName}\")");

                GenerateCodeForSettings(codeBuilder, model.GetSettings<ContentTypeSettings>());
                AddSettingsWithout<ContentTypeSettings>(codeBuilder, model.Settings);
                GenerateCodeForParts(codeBuilder, model.Parts);
                codeBuilder.AppendLine(");");

                GenerateCodeForPartsWithFields(codeBuilder, model.Parts);

                return codeBuilder.ToString();
            }))
        .PlaceInContent(7);

    private void GenerateCodeForParts(StringBuilder codeBuilder, IEnumerable<ContentTypePartDefinition> parts)
    {
        foreach (var part in parts)
        {
            var partSettings = part.GetSettings<ContentTypePartSettings>();

            var firstLine = part.IsNamedPart()
                ? $"    .WithPart(\"{part.Name}\", \"{part.PartDefinition.Name}\", part => part"
                : $"    .WithPart(\"{part.Name}\", part => part";

            codeBuilder.AppendLine(firstLine);

            var partStartingLength = codeBuilder.Length;

            AddWithLine(codeBuilder, nameof(partSettings.DisplayName), partSettings.DisplayName);
            AddWithLine(codeBuilder, nameof(partSettings.Description), partSettings.Description);
            AddWithLine(codeBuilder, nameof(partSettings.Position), partSettings.Position);
            AddWithLine(codeBuilder, nameof(partSettings.DisplayMode), partSettings.DisplayMode);
            AddWithLine(codeBuilder, nameof(partSettings.Editor), partSettings.Editor);

            AddSettingsWithout<ContentTypePartSettings>(codeBuilder, part.Settings, 2 * IndentationDepth);

            // Checking if anything was added to the part's settings.
            if (codeBuilder.Length == partStartingLength)
            {
                // Remove ", part => part" and the line break.
                codeBuilder.Length -= 16;
                codeBuilder.Append(")" + Environment.NewLine);
            }
            else
            {
                codeBuilder.AppendLine("    )");
            }
        }
    }

    /// <summary>
    /// Building those parts that have fields separately (fields can't be configured inline in types).
    /// </summary>
    private void GenerateCodeForPartsWithFields(
        StringBuilder codeBuilder,
        IEnumerable<ContentTypePartDefinition> parts)
    {
        var partDefinitions = parts
            .Where(part => part.PartDefinition.Fields.Any())
            .Select(part => part.PartDefinition);
        foreach (var part in partDefinitions)
        {
            codeBuilder.AppendLine();
            codeBuilder.AppendLine(
                CultureInfo.InvariantCulture,
                $"await _contentDefinitionManager.AlterPartDefinitionAsync(\"{part.Name}\", part => part");

            var partSettings = part.GetSettings<ContentPartSettings>();
            if (partSettings.Attachable) codeBuilder.AppendLine("    .Attachable()");
            if (partSettings.Reusable) codeBuilder.AppendLine("    .Reusable()");

            AddWithLine(codeBuilder, nameof(partSettings.DisplayName), partSettings.DisplayName);
            AddWithLine(codeBuilder, nameof(partSettings.Description), partSettings.Description);
            AddWithLine(codeBuilder, nameof(partSettings.DefaultPosition), partSettings.DefaultPosition);

            AddSettingsWithout<ContentPartSettings>(codeBuilder, part.Settings);

            foreach (var field in part.Fields)
            {
                codeBuilder.AppendLine(CultureInfo.InvariantCulture, $"    .WithField(\"{field.Name}\", field => field");
                codeBuilder.AppendLine(CultureInfo.InvariantCulture, $"        .OfType(\"{field.FieldDefinition.Name}\")");

                var fieldSettings = field.GetSettings<ContentPartFieldSettings>();
                AddWithLine(codeBuilder, nameof(fieldSettings.DisplayName), fieldSettings.DisplayName);
                AddWithLine(codeBuilder, nameof(fieldSettings.Description), fieldSettings.Description);
                AddWithLine(codeBuilder, nameof(fieldSettings.Editor), fieldSettings.Editor);
                AddWithLine(codeBuilder, nameof(fieldSettings.DisplayMode), fieldSettings.DisplayMode);
                AddWithLine(codeBuilder, nameof(fieldSettings.Position), fieldSettings.Position);

                AddSettingsWithout<ContentPartFieldSettings>(codeBuilder, field.Settings, 2 * IndentationDepth);

                codeBuilder.AppendLine("    )");
            }

            codeBuilder.AppendLine(");");
        }
    }

    [return: NotNullIfNotNull(nameof(node))]
    private string? ConvertNode(JsonNode? node, int indentationDepth) =>
        node switch
        {
            JsonValue jsonValue => jsonValue.ToJsonString(),
            JsonArray jsonArray => ConvertJsonArray(jsonArray, indentationDepth),
            JsonObject jsonObject => ConvertJsonObject(jsonObject, indentationDepth),
            null => null,
            _ => throw new NotSupportedException($"Settings values of type {node.GetType()} are not supported."),
        };

    private string ConvertJsonArray(JsonArray jArray, int indentationDepth)
    {
        var indentation = new string(' ', indentationDepth + IndentationDepth);

        var items = jArray
            .Select(item => ConvertNode(item, indentationDepth + (2 * IndentationDepth)))
            .NotNull()
            .ToList();

        // If the items are formatted (for ListValueOption) then don't inject line-by-line formatting.
        if (items.Exists(item => item.ContainsOrdinalIgnoreCase(Environment.NewLine)))
        {
            var token = string.Join(string.Empty, items);
            return $"\n{indentation}[\n{token}{indentation}]";
        }

        // Otherwise, make sure that we have proper formatting for string arrays.
        if (items.Count == 0)
        {
            return "[]";
        }

        var stringArrayCodeBuilder = new StringBuilder();
        stringArrayCodeBuilder.AppendLine();
        stringArrayCodeBuilder.AppendLine(CultureInfo.InvariantCulture, $"{indentation}[");

        var itemIndentation = new string(' ', indentationDepth + (2 * IndentationDepth));

        foreach (var item in items)
        {
            stringArrayCodeBuilder.AppendLine(CultureInfo.InvariantCulture, $"{itemIndentation}{item},");
        }

        stringArrayCodeBuilder.Append(CultureInfo.InvariantCulture, $"{indentation}]");

        return stringArrayCodeBuilder.ToString();
    }

    private string ConvertJsonObject(JsonObject jsonObject, int indentationDepth)
    {
        var braceIndentation = new string(' ', indentationDepth);
        var propertyIndentation = new string(' ', indentationDepth + IndentationDepth);
        var nameNode = jsonObject["name"];
        var valueNode = jsonObject["value"];
        if (nameNode is { } name && valueNode is { } value)
        {
            var objectCodeBuilder = new StringBuilder();
            objectCodeBuilder.AppendLine(CultureInfo.InvariantCulture, $"{braceIndentation}new ListValueOption");
            objectCodeBuilder.AppendLine(CultureInfo.InvariantCulture, $"{braceIndentation}{{");
            objectCodeBuilder.AppendLine(CultureInfo.InvariantCulture, $"{propertyIndentation}Name = \"{name}\",");
            objectCodeBuilder.AppendLine(CultureInfo.InvariantCulture, $"{propertyIndentation}Value = \"{value}\",");
            objectCodeBuilder.AppendLine(CultureInfo.InvariantCulture, $"{braceIndentation}}},");

            return objectCodeBuilder.ToString();
        }

        // Using a quoted string so it doesn't mess up the syntax highlighting of the rest of the code.
        return T["\"FIX ME! Couldn't determine the actual type to instantiate.\" {0}", jsonObject.ToString()];
    }

    private void AddSettingsWithout<T>(StringBuilder codeBuilder, JsonObject settings, int indentationDepth = IndentationDepth)
    {
        var filteredSettings = settings
            .Where(pair => pair.Key != typeof(T).Name && pair.Value is JsonObject)
            .Select(pair => (pair.Key, pair.Value as JsonObject));

        foreach (var (typeName, properties) in filteredSettings)
        {
            if (properties?.Count > 0)
            {
                AddSettings(codeBuilder, properties, typeName, indentationDepth);
            }
        }
    }

    private void GenerateCodeForSettings(StringBuilder codeBuilder, ContentTypeSettings contentTypeSettings)
    {
        // First handle those configs that are used via properties of ContentTypeSettings. Instantiating
        // ContentTypeSettings would override the other configs set with their own methods, so those come below.
        var hasCategory = !string.IsNullOrEmpty(contentTypeSettings.Category);
        var hasThumbnailPath = !string.IsNullOrEmpty(contentTypeSettings.ThumbnailPath);
        var hasDescription = !string.IsNullOrEmpty(contentTypeSettings.Description);

        if (hasCategory || hasThumbnailPath || hasDescription)
        {
            var json = new JsonObject();

            if (hasCategory) json["Category"] = contentTypeSettings.Category;
            if (hasThumbnailPath) json["ThumbnailPath"] = contentTypeSettings.ThumbnailPath;
            if (hasDescription) json["Description"] = contentTypeSettings.Description;

            AddSettings(codeBuilder, json, nameof(ContentTypeSettings));
        }

        // Next, handle those configs that have their own config methods.
        if (contentTypeSettings.Creatable) codeBuilder.AppendLine("    .Creatable()");
        if (contentTypeSettings.Listable) codeBuilder.AppendLine("    .Listable()");
        if (contentTypeSettings.Draftable) codeBuilder.AppendLine("    .Draftable()");
        if (contentTypeSettings.Versionable) codeBuilder.AppendLine("    .Versionable()");
        if (contentTypeSettings.Securable) codeBuilder.AppendLine("    .Securable()");

        if (!string.IsNullOrEmpty(contentTypeSettings.Stereotype))
        {
            codeBuilder.AppendLine(CultureInfo.InvariantCulture, $"    .Stereotype(\"{contentTypeSettings.Stereotype}\")");
        }
    }

    private void AddSettings(StringBuilder codeBuilder, JsonObject settings, string typeName, int indentationDepth = IndentationDepth)
    {
        var indentation = new string(' ', indentationDepth);

        codeBuilder.AppendLine(CultureInfo.InvariantCulture, $"{indentation}.WithSettings(new {typeName}");
        codeBuilder.AppendLine(indentation + "{");

        foreach (var (name, value) in settings)
        {
            codeBuilder.AppendLine(
                CultureInfo.InvariantCulture,
                $"{indentation}    {name} = {ConvertNode(value, indentationDepth) ?? EmptyString},");
        }

        codeBuilder.AppendLine(indentation + "})");
    }

    private static void AddWithLine(StringBuilder codeBuilder, string name, string value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            codeBuilder.AppendLine(CultureInfo.InvariantCulture, $"        .With{name}(\"{value}\")");
        }
    }
}
