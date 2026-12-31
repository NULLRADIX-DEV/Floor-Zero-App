using System.Text;

namespace FloorZero.Host;

public sealed class ConsoleHiddenInput(bool inputRedirected, Func<ConsoleKeyInfo> readKey, Func<bool> keyAvailable) : IHiddenInput
{
    public ConsoleHiddenInput()
        : this(Console.IsInputRedirected, () => Console.ReadKey(intercept: true), () => Console.KeyAvailable)
    {
    }

    public void EnsureAvailable()
    {
        if (inputRedirected)
        {
            throw new HostException(
                "Passwörter lassen sich nur in einer Konsole verdeckt eingeben. Bitte in PowerShell starten und die Eingabe nicht umleiten.");
        }
    }

    public string Read()
    {
        EnsureAvailable();
        var value = new StringBuilder();
        while (readKey() is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                value.Length = Math.Max(value.Length - 1, 0);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                value.Append(key.KeyChar);
            }
        }

        return value.ToString();
    }

    public bool Discard()
    {
        var found = false;
        while (!inputRedirected && keyAvailable())
        {
            found |= !char.IsControl(readKey().KeyChar);
        }

        return found;
    }
}
