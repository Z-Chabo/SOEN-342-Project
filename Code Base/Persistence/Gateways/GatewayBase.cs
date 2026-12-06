using System;
using Microsoft.Data.Sqlite;

/// <summary>Shared connection and command helpers for table gateways.</summary>
public abstract class GatewayBase
{
    protected GatewayBase(DatabaseConnection databaseConnection)
    {
        DatabaseConnection = databaseConnection ??
            throw new ArgumentNullException(nameof(databaseConnection));
    }

    protected DatabaseConnection DatabaseConnection { get; }

    protected T WithConnection<T>(SqliteConnection? connection,
        SqliteTransaction? transaction,
        Func<SqliteConnection, SqliteTransaction?, T> operation)
    {
        if (transaction is not null)
        {
            if (connection is not null && !ReferenceEquals(connection, transaction.Connection))
                throw new ArgumentException("The transaction belongs to a different connection.", nameof(transaction));
            return operation(transaction.Connection!, transaction);
        }

        if (connection is not null)
        {
            if (connection.State != System.Data.ConnectionState.Open)
                throw new InvalidOperationException("The supplied connection must be open.");
            return operation(connection, null);
        }

        using SqliteConnection ownedConnection = DatabaseConnection.CreateConnection();
        return operation(ownedConnection, null);
    }

    protected static SqliteCommand CreateCommand(SqliteConnection connection,
        SqliteTransaction? transaction, string sql)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command;
    }
}
