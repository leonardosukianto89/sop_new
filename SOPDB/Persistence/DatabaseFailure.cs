using MySqlConnector;
using Npgsql;

namespace SOPDB.Persistence;

public static class DatabaseFailure
{
    public static bool IsUniqueViolation(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current is PostgresException { SqlState: "23505" } || current is MySqlException { Number: 1062 }) return true;
        return false;
    }

    public static bool IsRetryable(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current is PostgresException { SqlState: "40001" or "40P01" } || current is MySqlException { Number: 1205 or 1213 }) return true;
        return false;
    }
}
