// language: C#, file: windows-app-shell/CloudSyncService.cs, target: PCS5 Automatic Cloud Sync (Google Drive / OneDrive / Dropbox / Custom Folder)
namespace PCS5;

public sealed class CloudSyncService
{
    public static List<object> DetectCloudFolders()
    {
        var found = new List<object>();
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidates = new (string label, string path)[]
        {
            ("OneDrive", Environment.GetEnvironmentVariable("OneDrive") ?? Path.Combine(home, "OneDrive")),
            ("Google Drive", Path.Combine(home, "Google Drive")),
            ("Google Drive (Meu Drive)", @"G:\Meu Drive"),
            ("Google Drive (My Drive)", @"G:\My Drive"),
            ("Dropbox", Path.Combine(home, "Dropbox")),
        };

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (label, path) in candidates)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) continue;
            string full = Path.GetFullPath(path);
            if (!seen.Add(full)) continue;
            found.Add(new { label, path = Path.Combine(full, "PCS5-CloudSync") });
        }
        return found;
    }

    public object SyncNow(PCS5ConfigData cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg.CloudSyncDir))
            return new { ok = false, error = "Escolha uma pasta de nuvem (Google Drive / OneDrive) primeiro." };

        try
        {
            string root = cfg.CloudSyncDir;
            string cloudMcd = Path.Combine(root, "memcards");
            string cloudStates = Path.Combine(root, "sstates");
            Directory.CreateDirectory(cloudMcd);
            Directory.CreateDirectory(cloudStates);

            int uploaded = 0;
            int downloaded = 0;
            int skipped = 0;

            void SyncPair(string localDir, string remoteDir, string[] exts)
            {
                if (string.IsNullOrWhiteSpace(localDir)) return;
                Directory.CreateDirectory(localDir);
                Directory.CreateDirectory(remoteDir);

                var allNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var f in Directory.EnumerateFiles(localDir))
                    if (exts.Contains(Path.GetExtension(f).ToLowerInvariant())) allNames.Add(Path.GetFileName(f));
                foreach (var f in Directory.EnumerateFiles(remoteDir))
                    if (exts.Contains(Path.GetExtension(f).ToLowerInvariant())) allNames.Add(Path.GetFileName(f));

                foreach (var name in allNames)
                {
                    string loc = Path.Combine(localDir, name);
                    string rem = Path.Combine(remoteDir, name);
                    bool hasLoc = File.Exists(loc);
                    bool hasRem = File.Exists(rem);

                    if (hasLoc && !hasRem)
                    {
                        File.Copy(loc, rem, overwrite: true);
                        uploaded++;
                    }
                    else if (!hasLoc && hasRem)
                    {
                        File.Copy(rem, loc, overwrite: true);
                        downloaded++;
                    }
                    else if (hasLoc && hasRem)
                    {
                        DateTime tLoc = File.GetLastWriteTimeUtc(loc);
                        DateTime tRem = File.GetLastWriteTimeUtc(rem);
                        if ((tLoc - tRem).TotalSeconds > 2)
                        {
                            File.Copy(loc, rem, overwrite: true);
                            uploaded++;
                        }
                        else if ((tRem - tLoc).TotalSeconds > 2)
                        {
                            // Keep safety backup before replacing local save
                            try { File.Copy(loc, loc + ".bak", overwrite: true); } catch { }
                            File.Copy(rem, loc, overwrite: true);
                            downloaded++;
                        }
                        else
                        {
                            skipped++;
                        }
                    }
                }
            }

            SyncPair(cfg.MemcardsDir, cloudMcd, [".ps2", ".mcd"]);
            SyncPair(cfg.SavestatesDir, cloudStates, [".p2s", ".pcs5s", ".png"]);

            // Sync PlayStation 3 SaveData folders (dev_hdd0/home/00000001/savedata)
            try
            {
                string ps3Saves = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(cfg.MemcardsDir) ?? "") ?? "", "runtime", "rpcs3", "dev_hdd0", "home", "00000001", "savedata");
                if (Directory.Exists(ps3Saves))
                {
                    string cloudPs3 = Path.Combine(root, "ps3-savedata");
                    Directory.CreateDirectory(cloudPs3);
                    foreach (var sub in Directory.GetDirectories(ps3Saves))
                    {
                        string name = Path.GetFileName(sub);
                        string dst = Path.Combine(cloudPs3, name);
                        Directory.CreateDirectory(dst);
                        foreach (var f in Directory.GetFiles(sub, "*", SearchOption.AllDirectories))
                        {
                            string rel = Path.GetRelativePath(sub, f);
                            string target = Path.Combine(dst, rel);
                            Directory.CreateDirectory(Path.GetDirectoryName(target) ?? dst);
                            if (!File.Exists(target) || File.GetLastWriteTimeUtc(f) > File.GetLastWriteTimeUtc(target).AddSeconds(2))
                            {
                                File.Copy(f, target, true);
                                uploaded++;
                            }
                        }
                    }
                }
            }
            catch { }

            return new
            {
                ok = true,
                cloudDir = root,
                uploaded,
                downloaded,
                skipped,
                syncedAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
            };
        }
        catch (Exception ex)
        {
            return new { ok = false, error = ex.Message };
        }
    }
}
