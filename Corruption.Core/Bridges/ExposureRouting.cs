namespace Corruption.Core;

public enum ExposureSource { Auto, Cummy, Slappy, Off }
public enum CummyPresence { Unknown, Absent, Active }

public static class ExposureRouting
{
    // No Cummy API answer is not evidence that an installed, running Cummy is absent.
    public static ExposureSource Resolve(ExposureSource mode, CummyPresence cummy, bool senderLoaded)
        => (mode, cummy) switch
        {
            (ExposureSource.Auto or ExposureSource.Cummy, CummyPresence.Active) => ExposureSource.Cummy,
            (ExposureSource.Auto or ExposureSource.Slappy, CummyPresence.Absent) when senderLoaded => ExposureSource.Slappy,
            _ => ExposureSource.Off,
        };

    public static string Receive(string? json, bool frameworkThread, Func<ExposureEvent, string> report)
    {
        if (!frameworkThread) return ApiOutcomes.WrongThread;
        try
        {
            return ExposureEvent.TryParse(json, out var e) ? report(e) : "invalid";
        }
        catch (Exception)
        {
            // Never log the payload or expose private state in a failure message.
            return ApiOutcomes.Error;
        }
    }
}
