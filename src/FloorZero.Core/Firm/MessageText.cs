namespace FloorZero.Core.Firm;

public static class MessageText
{
    // Quoted, so that no text can pose as another sender
    public static string Of(Message message, IReadOnlyList<Person> people) =>
        $"[Nachricht {message.Number}] {SenderOf(message, people)}{(message.ForCeo ? " an den CEO" : string.Empty)}:\n"
        + TextParts.Quote(message.Text);

    private static string SenderOf(Message message, IReadOnlyList<Person> people) => message.Sender switch
    {
        MessageSender.Ceo => "CEO",
        MessageSender.System => "Floor Zero",
        _ => TextParts.NameOf(message.PersonId, people),
    };
}
