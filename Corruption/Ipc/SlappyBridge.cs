using System;
using System.Linq;
using Corruption.Core;

namespace Corruption.Ipc;

/// Corruption's view of Slappy & Grabby: whether it's there, what its heart can do, pressing the heart for a climax
/// Corruption fired, and the links between the local player and a partner. Slappy never says a climax happened, so
/// nothing here feeds back into what Corruption pays. Framework thread only: Slappy answers other threads with nothing.
public sealed class SlappyBridge
{
    private const int MinimumApiVersion = 2;
    private static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PressRetryEvery = TimeSpan.FromMilliseconds(250);

    /// How long a press keeps trying while Slappy doesn't offer the heart yet.
    private static readonly TimeSpan PressFor = TimeSpan.FromSeconds(3);

    private readonly SlappyIpc client = new(Plugin.PluginInterface);
    private DateTime nextPoll = DateTime.MinValue;
    private DateTime pressUntil = DateTime.MinValue;
    private DateTime nextPress = DateTime.MinValue;
    private int heart;

    /// Slappy is loaded, new enough and switched on.
    public bool IsAvailable { get; private set; }

    /// Slappy has been looked for at least once, so "not there" can be believed.
    public bool Checked { get; private set; }

    /// What works, for the UI.
    public string Status { get; private set; } = "未安装";

    /// Why Slappy last refused a link, until one starts. Null for none.
    public string? LastRefusal { get; private set; }

    /// What the heart can do now, as <see cref="SlappyRules"/> bits. Null while Slappy isn't available. Only read while
    /// <c>active</c> was last passed to <see cref="Update"/>; otherwise 0.
    public int? Heart => IsAvailable ? heart : null;

    /// Every frame. <paramref name="active"/>: a scene is running, or something from one still depends on the heart.
    /// Slappy only works the heart out while it's asked every few seconds, so it's asked once a second while it matters.
    public void Update(DateTime now, bool active)
    {
        if (now >= nextPoll)
        {
            nextPoll = now + PollEvery;
            var version = client.ApiVersion();
            var enabled = version >= MinimumApiVersion && client.IsEnabled();
            IsAvailable = enabled;
            Checked = true;
            Status = version == 0 ? "未安装"
                : version < MinimumApiVersion ? $"版本过旧：其插件 API 为 v{version}，Corruption 需要 v{MinimumApiVersion} 或更高版本"
                : !enabled ? "已在 Slappy & Grabby 中关闭"
                : client.LinksOn() ? "已连接"
                : "已连接。Slappy & Grabby 中的 DPS 已关闭，因此无法建立链接";
            heart = enabled && (active || now < pressUntil) ? client.HeartState() : 0;
            if (!enabled) LastRefusal = null;
        }
        if (now < pressUntil && now >= nextPress) TryPress(now);
    }

    /// Presses the climax heart for a climax Corruption fired, or its Cum button when no heart is offered. While Slappy offers neither yet, such as in its wait
    /// after the last climax, this keeps trying for a few seconds and then gives up.
    public void PressClimax(DateTime now)
    {
        if (!IsAvailable) return;
        pressUntil = now + PressFor;
        TryPress(now);
    }

    private void TryPress(DateTime now)
    {
        nextPress = now + PressRetryEvery;
        var state = client.HeartState();
        // Slappy offers the climax heart only while something of its own is going, such as a link. Without that there is
        // only its Cum button, Squirt for a pussy, which shows the same climax.
        var climax = (state & SlappyRules.CanClimax) != 0;
        if (!climax && (state & SlappyIpc.CanCum) == 0) return;
        if (!(climax ? client.PressClimax() : client.PressCum())) return;
        pressUntil = DateTime.MinValue;
        Plugin.Log.Debug(climax ? "Slappy: pressed the climax heart." : "Slappy: no climax heart offered, pressed Cum.");
    }

    /// The safeword: nothing more is pressed.
    public void CancelPress() => pressUntil = DateTime.MinValue;

    private static int? SpotOf(string hole) => hole switch
    {
        CreampieAim.Pussy => SlappyIpc.SpotPussy,
        CreampieAim.Ass => SlappyIpc.SpotAnus,
        _ => null,
    };

    /// Every link the local player is in, by object table index: started by them, by their pair, or by a plugin.
    /// Empty while Slappy isn't available.
    public System.Collections.Generic.List<(int Giver, int Receiver, int Spot, bool Mine)> Links()
        => IsAvailable ? client.Links() : [];

    /// Asks for a link from the local player into that hole of a partner. Empty when it started or the partner was
    /// asked, null when that link was already going, otherwise why not.
    public string? StartLink(int partner, int me, string hole)
    {
        if (SpotOf(hole) is not { } spot) return "Slappy & Grabby has no link for that.";
        if (!IsAvailable) return SlappyIpc.Unavailable;
        if (client.Links().Any(l => l.Giver == me && l.Receiver == partner && l.Spot == spot)) return null;
        var reply = client.StartLink(partner, spot, receive: false, ask: false);
        LastRefusal = reply.Length > 0 ? reply : null;
        Plugin.Log.Debug($"Slappy: link into {hole} of actor {partner}: {(reply.Length > 0 ? reply : "started or asked")}");
        return reply;
    }

    /// Ends the link from the local player into that hole of a partner. False when it wasn't going.
    public bool EndLink(int partner, string hole)
        => SpotOf(hole) is { } spot && client.EndLink(partner, spot, receive: false);
}
