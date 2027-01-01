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
        return who + (state.Strokes >= 1 ? $"，每分钟 {state.Strokes:0} 次抽插" : "，静止不动");
    }

    /// Like "You're in Bob's ass" or "Bob is in your mouth".
    public static string Describe(Contact contact, string? partner)
    {
        var name = string.IsNullOrEmpty(partner) ? null : partner.Split(' ')[0];
        var opening = contact.Opening switch { CreampieAim.Pussy => "阴道", CreampieAim.Ass => "后穴", ContactAim.Mouth => "嘴部", _ => contact.Opening };
        return contact.Entering ? $"你正插在{(name is null ? "对方" : name + "的")}{opening}里" : $"{name ?? "你的伙伴"}正插在你的{opening}里";
    }
}
