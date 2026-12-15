using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

internal static class Storage
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("PSSAutoLogin.CurrentUser.v1");
    private static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PSSAutoLogin");
    private static readonly string AccountPath = Path.Combine(DataDirectory, "accounts.dat");
    private static readonly string ConfigPath = Path.Combine(DataDirectory, "settings.json");
    private static bool accountsLoaded;
    private static string accountRevision;

    public static List<Account> LoadAccounts()
    {
        accountsLoaded = false;
        byte[] data = ReadAccountData();
        List<Account> result = data == null ? new List<Account>() : DecodeAccounts(Deserialize<AccountFile>(data));
        accountRevision = Revision(data);
        accountsLoaded = true;
        return result;
    }

    private static byte[] ReadAccountData()
    {
        try { return File.ReadAllBytes(AccountPath); }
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
        if (file == null || file.Accounts == null) throw new InvalidDataException();
        List<Account> result = new List<Account>();
        HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AccountRecord record in file.Accounts)
        {
            if (record == null || String.IsNullOrWhiteSpace(record.Id) || !ids.Add(record.Id)
                || String.IsNullOrWhiteSpace(record.Name)) throw new InvalidDataException();
            string username = Unprotect(record.UsernameCipher);
            if (String.IsNullOrWhiteSpace(username)) throw new InvalidDataException();
            result.Add(new Account
            {
                Id = record.Id,
                Name = record.Name,
                Username = username,
                Password = Unprotect(record.PasswordCipher)
            });
        }
        return result;
    }

    public static void SaveAccounts(List<Account> accounts)
    {
        if (!accountsLoaded) throw new InvalidOperationException("账号文件未成功读取，已禁止写入。");
        Directory.CreateDirectory(DataDirectory);
        AccountFile file = new AccountFile { Accounts = new List<AccountRecord>() };
        foreach (Account account in accounts)
        {
            file.Accounts.Add(new AccountRecord
            {
                Id = account.Id,
                Name = account.Name,
                UsernameCipher = Protect(account.Username),
                PasswordCipher = Protect(account.Password)
            });
        }
        byte[] data = Serialize(file);
        string revision = Revision(data);
        // Serialize writers from separate instances, then reject a stale editor snapshot.
        using (new FileStream(AccountPath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, 1, FileOptions.DeleteOnClose))
        {
            if (Revision(ReadAccountData()) != accountRevision)
                throw new InvalidOperationException("账号文件已被其他程序修改，请重新启动登录器。");
            WriteAtomic(AccountPath, data, accountRevision != null);
            accountRevision = revision;
        }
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
        byte[] clear = Encoding.UTF8.GetBytes(value ?? String.Empty);
        byte[] encrypted = ProtectedData.Protect(clear, Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encrypted);
    }

    private static string Unprotect(string value)
    {
        byte[] encrypted = Convert.FromBase64String(value);
        byte[] clear = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(clear);
    }

    private static void WriteAtomic(string path, byte[] data, bool replace)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (FileStream stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(data, 0, data.Length);
                stream.Flush(true);
            }
            if (replace) File.Replace(temp, path, null);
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

