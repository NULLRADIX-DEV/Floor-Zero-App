namespace FloorZero.Host.App.Contracts;

public enum PreviewKind { Picture, Video, Page, Text, File }

public sealed record PreviewView(Guid Id, string Title, PreviewKind Kind, string Device, bool Here, long Bytes);

public sealed record OpenPreviewRequest(Guid PreviewId);

public sealed record PreviewLink(string Url);
