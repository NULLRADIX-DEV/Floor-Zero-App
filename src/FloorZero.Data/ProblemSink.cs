namespace FloorZero.Data;

internal sealed class ProblemSink(Action<string> raise)
{
    public void Report(string text)
    {
        try
        {
            raise(text);
        }
        catch (Exception)
        {
            // A broken listener must never stop the outbox
        }
    }
}
