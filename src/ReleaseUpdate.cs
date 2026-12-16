using System;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

[DataContract]
internal sealed class ReleaseUpdate
{
    private const string Repo = "wbw0880-GH/PSSAutoLogin";
    [DataMember(Name = "tag_name", IsRequired = true)] public string Tag { get; set; }
    [DataMember(Name = "draft", IsRequired = true)] public bool Draft { get; set; }
    [DataMember(Name = "prerelease", IsRequired = true)] public bool Preview { get; set; }
    [DataMember(Name = "assets", IsRequired = true)] public Asset[] Files { get; set; }
    [DataContract]
    internal sealed class Asset
    {
        [DataMember(Name = "name")] public string Name { get; set; }
        [DataMember(Name = "size")] public int Size { get; set; }
        [DataMember(Name = "digest")] public string Digest { get; set; }
        [DataMember(Name = "state")] public string State { get; set; }
    }

    public Asset Package()
    {
        if (Draft || Preview || Tag == null || !Regex.IsMatch(Tag, @"\Av[0-9]+\.[0-9]+\.[0-9]+\z"))
            throw new InvalidDataException();
        foreach (Asset file in Files)
        {
            if (file.Name == "PSSAutoLogin-" + Tag + ".zip" && file.State == "uploaded" &&
                file.Size > 0 && file.Size <= 100 * 1024 * 1024 &&
                Regex.IsMatch(file.Digest ?? "", @"\Asha256:[a-fA-F0-9]{64}\z")) return file;
        }
        throw new InvalidDataException();
    }

    public bool NewerThan(string version)
    {
        Package();
        return new Version(Tag.Substring(1)) > new Version(version);
    }

    private static HttpWebResponse Request(string url)
    {
        // Legacy Framework applications can default to protocols GitHub no longer accepts.
        if (ServicePointManager.SecurityProtocol != SecurityProtocolType.SystemDefault)
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.UserAgent = "PSSAutoLogin-Update";
        req.Timeout = 20000;
        req.ReadWriteTimeout = 90000;
        req.MaximumAutomaticRedirections = 3;
        HttpWebResponse response = (HttpWebResponse)req.GetResponse();
        if (response.ResponseUri.Scheme == "https" && response.StatusCode == HttpStatusCode.OK) return response;
        response.Close();
        throw new InvalidDataException();
    }

    public static ReleaseUpdate Latest()
    {
        using (HttpWebResponse response = Request("https://api.github.com/repos/" + Repo + "/releases/latest"))
        using (Stream stream = response.GetResponseStream())
            return (ReleaseUpdate)new DataContractJsonSerializer(typeof(ReleaseUpdate)).ReadObject(stream);
    }

    internal void Verify(byte[] data)
    {
        Asset file = Package();
        using (SHA256 sha = SHA256.Create())
        {
            string actual = "sha256:" + BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
            if (file.Size != data.Length || !String.Equals(actual, file.Digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
        }
    }

    public void Download(string path)
    {
        Asset file = Package();
        using (HttpWebResponse response = Request("https://github.com/" + Repo + "/releases/download/" + Tag + "/" + file.Name))
        using (Stream stream = response.GetResponseStream())
        {
            byte[] data = new byte[file.Size];
            int total = 0;
            while (total < data.Length)
            {
                int read = stream.Read(data, total, data.Length - total);
                if (read == 0) throw new InvalidDataException();
                total += read;
            }
            if (stream.ReadByte() != -1) throw new InvalidDataException();
            Verify(data);
            Storage.WriteAtomic(path, data, false);
        }
    }
}
