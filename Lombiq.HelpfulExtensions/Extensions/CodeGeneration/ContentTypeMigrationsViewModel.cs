using System;

namespace Lombiq.HelpfulExtensions.Extensions.CodeGeneration;

public class ContentTypeMigrationsViewModel
{
    internal Lazy<string> MigrationCodeLazy { get; set; } = new(() => string.Empty);
    public string MigrationCode => MigrationCodeLazy.Value;
}
