using System.Text;
using FloorZero.Host.App;
using FloorZero.WebTypes;

if (args is not [var path])
{
    Console.Error.WriteLine("usage: FloorZero.WebTypes <target file>");
    return 1;
}

var target = new FileInfo(path);
var content = Encoding.UTF8.GetBytes(TypeScriptWriter.Write(typeof(AppContract)));
if (target.Exists && File.ReadAllBytes(target.FullName).AsSpan().SequenceEqual(content)) return 0;

target.Directory!.Create();
File.WriteAllBytes(target.FullName, content);
return 0;
