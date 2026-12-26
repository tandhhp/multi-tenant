namespace MultiTenant.BuildingBlocks.Application;

public sealed record ModuleCatalogItem(
    string Code,
    string Name,
    string Category,
    bool IsCore,
    IReadOnlyList<string> DependsOn);

public sealed record PermissionDefinition(
    string Code,
    string ModuleCode,
    string Description);

public interface IModuleRegistry
{
    IReadOnlyList<ModuleCatalogItem> GetModules();
    IReadOnlyList<PermissionDefinition> GetPermissions();
}
