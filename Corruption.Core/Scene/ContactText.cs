namespace Corruption.Core;

/// Contact in words, as the local player reads it.
public static class ContactText
{
    /// The whole line: who is in whom and the rhythm, or only who is in whom when the depth couldn't be measured.
    public static string Line(in ContactState state, string? partner)
    {
        if (state.Contact is not { } contact) return "";
        var who = Describe(contact, partner);
        if (!contact.Measured) return who;
        return who + (state.Strokes >= 1 ? $", {state.Strokes:0} strokes a minute" : ", holding still");
    }

    /// Like "You're in Bob's ass" or "Bob is in your mouth".
    public static string Describe(Contact contact, string? partner)
    {
        var name = string.IsNullOrEmpty(partner) ? null : partner.Split(' ')[0];
        return contact.Entering ? $"You're in {(name is null ? "their" : name + "'s")} {contact.Opening}" : $"{name ?? "Your partner"} is in your {contact.Opening}";
    }
}
