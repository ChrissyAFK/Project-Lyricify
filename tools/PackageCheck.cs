using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;

// Runs beside each extracted application, with a fresh profile and no sign-in.
internal static class PackageCheck
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

    [STAThread]
    static int Main(string[] args)
    {
        string profile = Path.Combine(Path.GetTempPath(), "Lyricify-" + Guid.NewGuid().ToString("N"));
        try
        {
            var asm = Assembly.LoadFrom(Path.GetFullPath(args[0]));
            asm.GetType("Lyricify.App", true).GetMethod("Create", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, null);
            var studio = asm.GetType("Lyricify.Studio", true);
            var window = (Window)Activator.CreateInstance(studio, new object[] {profile, null});
            window.Show();
            window.UpdateLayout();
            var fonts = (IEnumerable<string>)asm.GetType("Lyricify.Lettering", true)
                .GetProperty("DisplayFonts").GetValue(null, null);
            if (fonts.Count() != 15) throw new Exception("Missing bundled font families");
            var toggle = studio.GetMethod("Toggle", Hidden);
            toggle.Invoke(window, null);
            var overlay = (Window)studio.GetField("overlay", Hidden).GetValue(window);
            overlay.UpdateLayout();
            if (!overlay.IsVisible) throw new Exception("Overlay did not appear");
            toggle.Invoke(window, null);
            if (overlay.IsVisible) throw new Exception("Overlay did not hide");
            window.Close();
            Console.WriteLine("{0} passed startup, font and overlay checks.", Path.GetFileName(args[0]));
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e.GetBaseException());
            return 1;
        }
        finally
        {
            File.Delete(Path.Combine(profile, "settings.json"));
            if (Directory.Exists(profile)) Directory.Delete(profile);
        }
    }
}
