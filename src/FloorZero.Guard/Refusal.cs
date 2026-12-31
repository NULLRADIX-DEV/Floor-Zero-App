namespace FloorZero.Guard;

internal sealed class Refusal(string reason) : Exception(reason)
{
    // Other exception texts can hold the token
    public static string Describe(Exception exception) =>
        "Der Wächter hat den Aufruf angehalten: " + exception switch
        {
            Refusal refusal => refusal.Message,
            TimeoutException or OperationCanceledException => "Der Host antwortet nicht rechtzeitig.",
            HttpRequestException => "Der Host ist nicht erreichbar.",
            _ => "Fehler im Wächter-Programm.",
        };
}
