namespace Corruption.Core;

/// The title and description of the two Cummy statuses Corruption shows through Moodles: layers worn, and creampies.
/// They get lewder as the character gets messier, and never name a partner, since Moodles show to everyone synced.
public static class CumStatusText
{
    /// By the number of layer stages worn: Marked (1), Glazed (2-4), Cum-Painted (5-9), Cum-Soaked (10 or more).
    public static (string Title, string Description) Layers(int stages) => Math.Max(1, stages) switch
    {
        1 => ("沾染", "一股新鲜黏稠的精液挂在对方皮肤上。"),
        var n and <= 4 => ("满面精光", $"被 {n} 股温热黏稠的精液涂满，还在发亮。"),
        var n and <= 9 => ("涂满精液", $"被 {n} 股浓稠的精液涂满，显然已经被反复使用过。"),
        var n => ("沾满精液", $"从头到脚浸满 {n} 股精液，滴着液体，一副被彻底用过的样子。"),
    };

    /// By the dripping holes, as MoodlesPlan's mask: pussy, ass, or both.
    public static (string Title, string Description) Creampie(int holes) => holes switch
    {
        MoodlesPlan.DrippingPussy => ("已内射", "她的阴道刚被灌满，浓稠温热的精液还在不断渗出。"),
        MoodlesPlan.DrippingAss => ("后穴内射", "她的后穴刚被灌满，精液还在不停地往外渗。"),
        _ => ("双重内射", "两个洞都被塞满，精液正从她的阴道和后穴往外漏。"),
    };
}
