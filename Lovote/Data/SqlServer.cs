using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace StiVoting.Data;

/// <summary>Creates connections to SQL Server using the connection string in appsettings.json.</summary>
public static class SqlServer
{
    public static Func<DbConnection> Connector(string connectionString) => () => new SqlConnection(connectionString);
}
