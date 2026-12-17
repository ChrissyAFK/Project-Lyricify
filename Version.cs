using System.Reflection;

[assembly: AssemblyTitle(Lyricify.Studio.AppTitle)]
[assembly: AssemblyProduct("Project Lyricify")]
[assembly: AssemblyDescription("Click-through lyrics overlay for Windows")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: AssemblyInformationalVersion(Lyricify.Release.Version)]

namespace Lyricify
{
    internal static class Release
    {
        public const string Version="0.1";
    }
}
