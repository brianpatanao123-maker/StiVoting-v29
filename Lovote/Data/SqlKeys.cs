using System.Data.Common;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace StiVoting.Data;

/// <summary>
/// Keeps the app's encryption keys (used for viewable voting codes and sign-in cookies) in the
/// SQL Server table DataProtectionKeys, so the whole election lives in one database.
/// </summary>
public class SqlKeys : IXmlRepository
{
    readonly Func<DbConnection> _connect;
    public SqlKeys(Func<DbConnection> connect) => _connect = connect;

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        var list = new List<XElement>();
        using var conn = _connect();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT KeyXml FROM dbo.DataProtectionKeys";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(XElement.Parse(r.GetString(0)));
        return list;
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var conn = _connect();
        conn.Open();
        Save(conn, friendlyName, element.ToString(SaveOptions.DisableFormatting));
    }

    /// <summary>Copies key files from the earlier version (App_Data/keys) so existing codes can still be shown.</summary>
    public void ImportLegacyKeys(string keysDir)
    {
        if (!Directory.Exists(keysDir)) return;
        using var conn = _connect();
        conn.Open();
        using (var count = conn.CreateCommand())
        {
            count.CommandText = "SELECT COUNT(*) FROM dbo.DataProtectionKeys";
            if (Convert.ToInt32(count.ExecuteScalar()) > 0) return;
        }
        foreach (var file in Directory.GetFiles(keysDir, "*.xml"))
        {
            Save(conn, Path.GetFileNameWithoutExtension(file), XElement.Load(file).ToString(SaveOptions.DisableFormatting));
            Console.WriteLine($"[sql] Copied encryption key {Path.GetFileName(file)} into SQL Server.");
        }
    }

    static void Save(DbConnection conn, string name, string xml)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM dbo.DataProtectionKeys WHERE FriendlyName = @n; INSERT INTO dbo.DataProtectionKeys (FriendlyName, KeyXml) VALUES (@n, @x);";
        var n = cmd.CreateParameter(); n.ParameterName = "@n"; n.Value = name; cmd.Parameters.Add(n);
        var x = cmd.CreateParameter(); x.ParameterName = "@x"; x.Value = xml; cmd.Parameters.Add(x);
        cmd.ExecuteNonQuery();
    }
}
