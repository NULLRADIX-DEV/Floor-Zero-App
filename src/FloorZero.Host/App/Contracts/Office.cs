using System.Globalization;
using System.Text.Json.Serialization;

namespace FloorZero.Host.App.Contracts;

public enum FigureHair { Short, Long, Curly, Bun, Pony, Cap, Scarf, Bald }

public enum FigureTop { Shirt, Tee, Hoodie, Sweater, Blazer }

public enum FigureExtra { None, Glasses, Beard, Phones }

public sealed record FigureLook(FigureHair Hair, double HairTone, double Skin, double Cloth, double Width, FigureTop Top, FigureExtra Extra);

// The id is the one of the person, or "ceo". No look: the standard one
public sealed record FigureView(string Id, Guid? PartnerId, FigureLook? Look) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id;
}

public enum MomentKind { Message, Passed, Failed }

// No receiver: the CEO
public sealed record MomentView(long Id, DateTimeOffset At, MomentKind Kind, Guid PersonId, Guid? ToPersonId) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id.ToString(CultureInfo.InvariantCulture);
}

public enum OfficeStyle { Solid, Dots }

public sealed record OfficeSettings(string Id, OfficeStyle Style, bool Messages, double Volume) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id;
}

public sealed record SaveFigureRequest(string Id, FigureLook? Look);

public sealed record SaveOfficeRequest(OfficeStyle Style, bool Messages, double Volume);
