using Corruption.Core;

namespace Corruption.Tests;

public class CumStatusTextTests
{
    [Theory]
    [InlineData(1, "沾染", "一股新鲜黏稠的精液挂在对方皮肤上。")]
    [InlineData(2, "满面精光", "被 2 股温热黏稠的精液涂满，还在发亮。")]
    [InlineData(4, "满面精光", "被 4 股温热黏稠的精液涂满，还在发亮。")]
    [InlineData(5, "涂满精液", "被 5 股浓稠的精液涂满，显然已经被反复使用过。")]
    [InlineData(7, "涂满精液", "被 7 股浓稠的精液涂满，显然已经被反复使用过。")]
    [InlineData(9, "涂满精液", "被 9 股浓稠的精液涂满，显然已经被反复使用过。")]
    [InlineData(10, "沾满精液", "从头到脚浸满 10 股精液，滴着液体，一副被彻底用过的样子。")]
    [InlineData(32, "沾满精液", "从头到脚浸满 32 股精液，滴着液体，一副被彻底用过的样子。")]
    public void LayersByTier(int stages, string title, string description)
        => Assert.Equal((title, description), CumStatusText.Layers(stages));

    [Theory]
    [InlineData(MoodlesPlan.DrippingPussy, "已内射")]
    [InlineData(MoodlesPlan.DrippingAss, "后穴内射")]
    [InlineData(MoodlesPlan.DrippingPussy | MoodlesPlan.DrippingAss, "双重内射")]
    public void CreampieByHoles(int holes, string title) => Assert.Equal(title, CumStatusText.Creampie(holes).Title);

    [Fact]
    public void EveryTextFitsMoodles()
    {
        var all = Enumerable.Range(1, 99).Select(CumStatusText.Layers)
            .Concat(new[] { 1, 2, 3 }.Select(CumStatusText.Creampie));
        Assert.All(all, t => Assert.InRange(t.Description.Length, 1, 80));
    }
}
