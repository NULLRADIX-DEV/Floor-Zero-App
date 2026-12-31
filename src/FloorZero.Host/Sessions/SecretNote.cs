using FloorZero.Core.Text;

namespace FloorZero.Host.Sessions;

public static class SecretNote
{
    // Nothing stored holds a secret, so a resume sends another text than the CEO wrote
    public static void Say(TextWriter output, string message)
    {
        if (SecretRedactor.ContainsSecret(message))
        {
            output.WriteLine(
                "Die Nachricht enthält ein Geheimnis. Gespeichert wird sie ohne, ein Fortsetzen schickt an der Stelle [entfernt].");
        }
    }
}
