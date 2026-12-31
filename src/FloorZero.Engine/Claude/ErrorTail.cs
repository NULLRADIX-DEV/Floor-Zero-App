using System.Text;
using FloorZero.Core.Text;

namespace FloorZero.Engine.Claude;

internal sealed class ErrorTail(IEnumerable<string> secrets)
{
    private const int Limit = 8192;
    private const int MaxKeyLines = 200;

    private readonly SecretMask _mask = new(secrets);
    private readonly StringBuilder _text = new();
    private readonly Lock _lock = new();
    private bool _inKey;
    private int _keyLines;

    public void Append(string line)
    {
        var safe = SecretRedactor.Redact(_mask.Apply(line));
        lock (_lock)
        {
            if (IsInsideKey(line)) return;
            _text.Append(safe).Append('\n');
            if (_text.Length > Limit)
            {
                _text.Remove(0, _text.Length - Limit);
            }
        }
    }

    // The redactor sees one line, the body of a key block has no mark of its own
    private bool IsInsideKey(string line)
    {
        var ends = line.Contains("-----END", StringComparison.Ordinal);
        if (_inKey)
        {
            _inKey = !ends && ++_keyLines < MaxKeyLines;
            return true;
        }

        _inKey = !ends && line.Contains("-----BEGIN", StringComparison.Ordinal) && line.Contains("PRIVATE KEY-----", StringComparison.Ordinal);
        _keyLines = 0;
        return false;
    }

    public override string ToString()
    {
        lock (_lock)
        {
            return _text.ToString();
        }
    }
}
