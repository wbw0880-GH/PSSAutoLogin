using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

internal static partial class Storage
{
    private const int AccountVersion = 3;
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("PSSAutoLogin.CurrentUser.v1");
    private static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PSSAutoLogin");
    private static readonly string AccountPath = Path.Combine(DataDirectory, "accounts.dat");
    private static readonly string ConfigPath = Path.Combine(DataDirectory, "settings.json");
    private static bool accountsLoaded;
    private static bool missingAccounts;
    private static string accountRevision;

    public static List<Account> LoadAccounts()
    {
        accountsLoaded = false;
        missingAccounts = false;
        byte[] data = ReadAccountData();
        if (data == null && (File.Exists(AccountPath + ".bak") || File.Exists(ManualPath)))
        {
            accountRevision = null;
            missingAccounts = true;
            throw new InvalidDataException("账号主文件不存在，请先检查本地备份。");
        }
        List<Account> result = data == null ? new List<Account>() : DecodeAccounts(Deserialize<AccountFile>(data));
        accountRevision = Revision(data);
        accountsLoaded = true;
        return result;
    }

    private static byte[] ReadAccountData()
    {
        return ReadOptionalFile(AccountPath);
    }

    private static byte[] ReadOptionalFile(string path)
    {
        try { return File.ReadAllBytes(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private static string Revision(byte[] data)
    {
        if (data == null) return null;
        using (SHA256 hash = SHA256.Create())
            return Convert.ToBase64String(hash.ComputeHash(data));
    }

    private static List<Account> DecodeAccounts(AccountFile file)
    {
        if (file == null || file.Accounts == null ||
            (file.Version != 0 && file.Version != 2 && file.Version != AccountVersion))
            throw new InvalidDataException();
        List<Account> result = new List<Account>();
        HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AccountRecord record in file.Accounts)
        {
            if (record == null || String.IsNullOrWhiteSpace(record.Id) || !ids.Add(record.Id))
                throw new InvalidDataException();
            if (file.Version == 0 && record.NameCipher != null) throw new InvalidDataException();
            if (file.Version < 3 && record.DetailsCipher != null) throw new InvalidDataException();
            string name = file.Version == 0 ? record.Name : Unprotect(record.NameCipher);
            string username = Unprotect(record.UsernameCipher);
            if (String.IsNullOrWhiteSpace(name) || String.IsNullOrWhiteSpace(username)) throw new InvalidDataException();
            result.Add(new Account
            {
                Id = record.Id,
                Name = name,
                Username = username,
                Password = Unprotect(record.PasswordCipher),
                Details = file.Version < 3 ? new AccountDetails() : DecodeDetails(record.DetailsCipher)
            });
        }
        return result;
    }

    private static AccountDetails DecodeDetails(string cipher)
    {
        byte[] clear = ProtectedData.Unprotect(Convert.FromBase64String(cipher), Entropy, DataProtectionScope.CurrentUser);
        try
        {
            AccountDetails details = Deserialize<AccountDetails>(clear);
            if (details == null || details.Group == null || details.Note == null) throw new InvalidDataException();
            return details;
        }
        finally { Array.Clear(clear, 0, clear.Length); }
    }

    private static byte[] EncodeAccounts(List<Account> accounts)
    {
        AccountFile file = new AccountFile { Version = AccountVersion, Accounts = new List<AccountRecord>() };
        foreach (Account account in accounts)
        {
            file.Accounts.Add(new AccountRecord
            {
                Id = account.Id,
                // Older clients read Name directly. Never put a user-supplied value there.
                Name = "账号 " + (file.Accounts.Count + 1),
                NameCipher = Protect(account.Name),
                UsernameCipher = Protect(account.Username),
                PasswordCipher = Protect(account.Password),
                DetailsCipher = ProtectBytes(Serialize(account.Details))
            });
        }
        return Serialize(file);
    }

    private static bool SameAccounts(List<Account> left, List<Account> right)
    {
        if (left.Count != right.Count) return false;
        for (int i = 0; i < left.Count; i++)
        {
            if (!left[i].HasSameContent(right[i])) return false;
        }
        return true;
    }

    private static FileStream LockAccountFiles()
    {
        Directory.CreateDirectory(DataDirectory);
        return new FileStream(AccountPath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    private static byte[] ReadUnchangedAccounts()
    {
        byte[] previous = ReadAccountData();
        if (Revision(previous) != accountRevision)
            throw new InvalidOperationException("账号文件已被其他程序修改，请重新启动登录器。");
        return previous;
    }

    public static void SaveAccounts(List<Account> accounts)
    {
        if (!accountsLoaded) throw new InvalidOperationException("账号文件未成功读取，已禁止写入。");
        using (LockAccountFiles())
        {
            byte[] previous = ReadUnchangedAccounts();
            if (previous == null && (File.Exists(AccountPath + ".bak") || File.Exists(ManualPath)))
                throw new InvalidOperationException();
            SaveAccountsLocked(accounts, previous);
        }
    }

    private static void SaveAccountsLocked(List<Account> accounts, byte[] previous)
    {
        string backup = AccountPath + ".bak";
        byte[] migratedBackup = null;
        if (previous != null)
        {
            AccountFile file = Deserialize<AccountFile>(previous);
            List<Account> oldAccounts = DecodeAccounts(file);
            // Logins without edits must not rotate the last useful backup.
            if (file.Version != 0 && SameAccounts(oldAccounts, accounts)) return;
            // Legacy files may contain plaintext display names, even email addresses.
            if (file.Version == 0) migratedBackup = EncodeAccounts(oldAccounts);
        }
        byte[] data = EncodeAccounts(accounts);
        if (!SameAccounts(accounts, DecodeAccounts(Deserialize<AccountFile>(data))))
            throw new InvalidDataException();
        string revision = Revision(data);
        if (migratedBackup != null) WriteAtomic(backup, migratedBackup, File.Exists(backup));
        WriteAtomic(AccountPath, data, previous != null, migratedBackup == null ? backup : null);
        accountRevision = revision;
    }

    public static ConfigData LoadConfig()
    {
        if (File.Exists(ConfigPath))
        {
            try
            {
                ConfigData loaded = Deserialize<ConfigData>(File.ReadAllBytes(ConfigPath));
                if (loaded != null) return NormalizeConfig(loaded);
            }
            catch
            {
            }
        }
        return NormalizeConfig(new ConfigData());
    }

    public static ViewSelection LoadSelection(ConfigData config)
    {
        if (String.IsNullOrEmpty(config.SelectionCipher)) return new ViewSelection();
        try
        {
            byte[] clear = ProtectedData.Unprotect(Convert.FromBase64String(config.SelectionCipher),
                Entropy, DataProtectionScope.CurrentUser);
            try { return Deserialize<ViewSelection>(clear) ?? new ViewSelection(); }
            finally { Array.Clear(clear, 0, clear.Length); }
        }
        catch (Exception) { return new ViewSelection(); }
    }

    public static void RememberSelection(ConfigData config, ViewSelection selection)
    {
        config.SelectionCipher = ProtectBytes(Serialize(selection));
    }

    public static void SaveConfig(ConfigData config)
    {
        Directory.CreateDirectory(DataDirectory);
        WriteAtomic(ConfigPath, Serialize(config), File.Exists(ConfigPath));
    }

    private static ConfigData NormalizeConfig(ConfigData config)
    {
        if (String.IsNullOrWhiteSpace(config.WindowTitle)) config.WindowTitle = "Pixel Starships";
        if (config.SettingsPoint == null) config.SettingsPoint = new PointSetting();
        if (config.LoginAsPoint == null) config.LoginAsPoint = new PointSetting();
        if (config.AccountPoint == null) config.AccountPoint = new PointSetting();
        if (!config.UseImageRecognition.HasValue) config.UseImageRecognition = true;
        if (config.MatchThreshold < 0.5 || config.MatchThreshold > 0.99) config.MatchThreshold = 0.88;
        if (config.StepTimeoutMs < 1000 || config.StepTimeoutMs > 30000) config.StepTimeoutMs = 5000;
        return config;
    }

    private static string Protect(string value)
    {
        return ProtectBytes(Encoding.UTF8.GetBytes(value ?? String.Empty));
    }

    private static string ProtectBytes(byte[] clear)
    {
        try
        {
            byte[] encrypted = ProtectedData.Protect(clear, Entropy, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(encrypted);
        }
        finally { Array.Clear(clear, 0, clear.Length); }
    }

    private static string Unprotect(string value)
    {
        byte[] encrypted = Convert.FromBase64String(value);
        byte[] clear = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
        try { return Encoding.UTF8.GetString(clear); }
        finally { Array.Clear(clear, 0, clear.Length); }
    }

    internal static void WriteAtomic(string path, byte[] data, bool replace, string backup = null)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (FileStream stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(data, 0, data.Length);
                stream.Flush(true);
            }
            if (replace) File.Replace(temp, path, backup);
            else File.Move(temp, path);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    private static byte[] Serialize<T>(T value)
    {
        DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
        using (MemoryStream stream = new MemoryStream())
        {
            serializer.WriteObject(stream, value);
            return stream.ToArray();
        }
    }

    private static T Deserialize<T>(byte[] data)
    {
        DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
        using (MemoryStream stream = new MemoryStream(data, false))
        {
            return (T)serializer.ReadObject(stream);
        }
    }
}

