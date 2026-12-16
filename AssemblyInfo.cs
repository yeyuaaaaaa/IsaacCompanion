using System.Reflection;

[assembly: AssemblyTitle(CompanionRelease.Title)]
[assembly: AssemblyProduct(CompanionRelease.Title)]
[assembly: AssemblyVersion(CompanionRelease.Version + ".0.0")]
[assembly: AssemblyFileVersion(CompanionRelease.Version + ".0.0")]
[assembly: AssemblyInformationalVersion(CompanionRelease.Version + ".0.0")]

internal static class CompanionRelease
{
    public const string Version = "4.7";
    public const string Title = "以撒随身面板 v" + Version;
}
