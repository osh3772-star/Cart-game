using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

// Phones only give tilt values to a secure (https) page, so the phone controller server needs a TLS
// certificate. Unity's runtime cannot create one, and a private key does not belong in the repository,
// so this makes a self-signed one on the developer's PC (Windows .NET via PowerShell) when the editor
// starts and before a build. Without it the game still serves the controller over plain http.
[InitializeOnLoad]
public class PhonePadCertificate : IPreprocessBuildWithReport
{
    public const string Path = "Assets/StreamingAssets/course03-controller/phonepad-cert.pfx";
    public int callbackOrder => 0;

    static PhonePadCertificate() { if (!File.Exists(Path) && !UnityEngine.Application.isBatchMode) EditorApplication.delayCall += () => Ensure(); }   // batch runs make it before a build only

    public void OnPreprocessBuild(BuildReport report) => Ensure();

    [MenuItem("Kart/Phone controller/Create TLS certificate")]
    static void EnsureMenu() => Ensure();

    public static bool Ensure()
    {
        if (File.Exists(Path)) return true;
        if (UnityEngine.Application.platform != UnityEngine.RuntimePlatform.WindowsEditor) { UnityEngine.Debug.LogWarning("Phone controller certificate: create one on Windows or serve plain http"); return false; }
        string full = System.IO.Path.GetFullPath(Path).Replace("'", "''");
        string script =
            "$lan = (Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } | Select-Object -First 1).IPv4Address.IPAddress; " +
            "$rsa = [Security.Cryptography.RSA]::Create(2048); " +
            "$req = New-Object Security.Cryptography.X509Certificates.CertificateRequest('CN=course03 phonepad', $rsa, [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1); " +
            "$san = New-Object Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder; " +
            "$san.AddDnsName('localhost'); $san.AddIpAddress([Net.IPAddress]::Loopback); if ($lan) { $san.AddIpAddress([Net.IPAddress]::Parse($lan)) }; " +
            "$req.CertificateExtensions.Add($san.Build()); " +
            "$made = $req.CreateSelfSigned([DateTimeOffset]::Now.AddDays(-1), [DateTimeOffset]::Now.AddYears(5)); " +
            $"[IO.File]::WriteAllBytes('{full}', $made.Export([Security.Cryptography.X509Certificates.X509ContentType]::Pfx, 'course03pad'))";
        try
        {
            var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + script.Replace("\"", "\\\"") + "\"") { CreateNoWindow = true, UseShellExecute = false });
            p.WaitForExit(20000);
        }
        catch (System.Exception e) { UnityEngine.Debug.LogWarning("Phone controller certificate not created: " + e.Message); }
        bool ok = File.Exists(Path);
        if (ok) { AssetDatabase.ImportAsset(Path); UnityEngine.Debug.Log("Phone controller certificate created (self-signed, not committed): " + Path); }
        return ok;
    }
}
