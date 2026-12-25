namespace PlantOps.Domain;

/// <summary>
/// The plant data source could not be reached or did not answer in time. Distinct from "no data":
/// callers must not report an unreachable machine as a healthy one.
/// </summary>
public sealed class DataSourceUnavailableException : Exception
{
    public DataSourceUnavailableException()
    {
    }

    public DataSourceUnavailableException(string message)
        : base(message)
    {
    }

    public DataSourceUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
