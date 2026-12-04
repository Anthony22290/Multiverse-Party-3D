#if UNITY_EDITOR
using System.Diagnostics;
using System.IO;
using UnityEngine;

/// Empaqueta la build de Windows de hoy en un .rar con WinRAR (si está instalado).
public static class RarPack
{
    public static string Pack()
    {
        string[] candidates = { @"C:\Program Files\WinRAR\Rar.exe", @"C:\Program Files (x86)\WinRAR\Rar.exe" };
        string rar = System.Array.Find(candidates, File.Exists);
        if (rar == null) return "FAIL WinRAR no encontrado";
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds"));
        string name = "MultiverseParty3D_" + System.DateTime.Now.ToString("yyyy-MM-dd");
        string outRar = Path.Combine(root, name + ".rar");
        if (File.Exists(outRar)) File.Delete(outRar);
        var p = Process.Start(new ProcessStartInfo(rar, $"a -r -m5 -idq \"{outRar}\" \"{name}\"") { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true });
        p.WaitForExit();
        return p.ExitCode == 0 && File.Exists(outRar) ? $"OK {outRar} · {new FileInfo(outRar).Length / 1048576} MB" : "FAIL rar exit " + p.ExitCode;
    }
}
#endif
