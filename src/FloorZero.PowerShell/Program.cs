using System.Text;
using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.PowerShell;

using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
var reading = ScriptText.Read(await input.ReadToEndAsync());
await using var output = Console.OpenStandardOutput();
await JsonSerializer.SerializeAsync(output, reading, PowerShellReading.Json);
