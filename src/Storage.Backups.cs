using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

internal static partial class Storage
{
    private static string ManualPath { get { return AccountPath + ".manual"; } }
    public static bool CanRestoreAccounts { get { return accountsLoaded || missingAccounts; } }

    internal sealed class BackupInfo
    {
        public readonly bool Manual;
        public readonly string Revision;
        public readonly DateTime Modified;
        public readonly int Count;

        public BackupInfo(bool manual, string revision, DateTime modified, int count)
        {
            Manual = manual;
            Revision = revision;
            Modified = modified;
            Count = count;
        }
    }

    private static List<Account> DecodeBackup(byte[] data, bool manual)
    {
        // Protect the manual snapshot as a whole, including account order and IDs.
        if (manual) data = ProtectedData.Unprotect(data, Entropy, DataProtectionScope.CurrentUser);
        return DecodeAccounts(Deserialize<AccountFile>(data));
    }

    public static BackupInfo InspectBackup(bool manual)
    {
        string path = manual ? ManualPath : AccountPath + ".bak";
        byte[] data = ReadOptionalFile(path);
        if (data == null) return new BackupInfo(manual, null, DateTime.MinValue, 0);
        int count = DecodeBackup(data, manual).Count;
        return new BackupInfo(manual, Revision(data), File.GetLastWriteTime(path), count);
    }

    // Compare the exact snapshot the user reviewed, even if the count has not changed.
    private static byte[] ReadConfirmedBackup(BackupInfo info)
    {
        byte[] data = ReadOptionalFile(info.Manual ? ManualPath : AccountPath + ".bak");
        if (Revision(data) != info.Revision) throw new InvalidOperationException();
        return data;
    }

    public static void CreateManualBackup(BackupInfo info)
    {
        if (!accountsLoaded || !info.Manual) throw new InvalidOperationException();
        using (LockAccountFiles())
        {
            byte[] current = ReadUnchangedAccounts();
            if (current == null) throw new InvalidOperationException();
            List<Account> saved = DecodeAccounts(Deserialize<AccountFile>(current));
            if (saved.Count == 0) throw new InvalidOperationException();
            ReadConfirmedBackup(info);
            byte[] data = ProtectedData.Protect(EncodeAccounts(saved), Entropy, DataProtectionScope.CurrentUser);
            if (!SameAccounts(saved, DecodeBackup(data, true))) throw new InvalidDataException();
            WriteAtomic(ManualPath, data, info.Revision != null);
        }
    }

    public static void DeleteManualBackup(BackupInfo info)
    {
        if (!accountsLoaded || !info.Manual || info.Revision == null) throw new InvalidOperationException();
        using (LockAccountFiles())
        {
            if (ReadUnchangedAccounts() == null) throw new InvalidOperationException();
            ReadConfirmedBackup(info);
            File.Delete(ManualPath);
        }
    }

    public static List<Account> PreviewAccounts(BackupInfo info)
    {
        if (!accountsLoaded || info == null || info.Count == 0) throw new InvalidOperationException();
        return DecodeBackup(ReadConfirmedBackup(info), info.Manual);
    }

    public static List<Account> RestoreSelected(BackupInfo info, HashSet<string> ids)
    {
        if (!accountsLoaded || ids.Count == 0) throw new InvalidOperationException();
        using (LockAccountFiles())
        {
            byte[] current = ReadUnchangedAccounts();
            List<Account> updated = DecodeAccounts(Deserialize<AccountFile>(current));
            int found = 0;
            foreach (Account item in PreviewAccounts(info))
            {
                if (!ids.Contains(item.Id)) continue;
                if (Account.Duplicate(updated, item)) throw new InvalidDataException();
                int at = updated.FindIndex(delegate(Account a) { return a.Id == item.Id; });
                if (at < 0) updated.Add(item);
                else updated[at] = item;
                found++;
            }
            if (found != ids.Count) throw new InvalidOperationException();
            SaveAccountsLocked(updated, current);
            return updated;
        }
    }

    public static List<Account> RestoreAccounts(BackupInfo info)
    {
        if (!CanRestoreAccounts || info.Revision == null || info.Count == 0)
            throw new InvalidOperationException();
        using (LockAccountFiles())
        {
            byte[] current = ReadUnchangedAccounts();
            List<Account> restored = DecodeBackup(ReadConfirmedBackup(info), info.Manual);
            if (restored.Count != info.Count) throw new InvalidDataException();
            SaveAccountsLocked(restored, current);
            missingAccounts = false;
            accountsLoaded = true;
            return restored;
        }
    }
}
