const string Whole = """{"Tokens":[],"Kinds":[],"EachTime":[],"Unclear":[],"NoKind":[]}""";

var wish = Console.In.ReadToEnd().Trim();
if (wish == "slow") Thread.Sleep(TimeSpan.FromSeconds(3.5));
while (wish == "endless") Console.Out.Write(Whole);
Console.Out.Write(wish switch
{
    "half" => Whole[..(Whole.Length / 2)],
    "second" => Whole + Whole,
    "nothing" => string.Empty,
    "part" => """{"Tokens":[],"Kinds":[]}""",
    "flood" => Whole + new string(' ', 5 * 1024 * 1024),
    _ => Whole,
});
return wish == "fail" ? 3 : 0;
