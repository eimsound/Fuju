using Fuju.iOS;

namespace Fuju.Tests.Typography;

[TestClass]
public sealed class iOSDynamicTypeTests
{
    [TestMethod]
    public void DefaultLargeAndUnknownCategoriesReturnZero()
    {
        Assert.AreEqual(0f, iOSDynamicType.TextScaleForCategory(null));
        Assert.AreEqual(0f, iOSDynamicType.TextScaleForCategory(""));
        Assert.AreEqual(0f, iOSDynamicType.TextScaleForCategory("UICTContentSizeCategoryL"));
        Assert.AreEqual(0f, iOSDynamicType.TextScaleForCategory("UIContentSizeCategoryLarge"));
        Assert.AreEqual(0f, iOSDynamicType.TextScaleForCategory("UIContentSizeCategoryUnspecified"));
    }

    [TestMethod]
    public void SmallerAndLargerCategoriesScaleRelativeToSeventeenPoints()
    {
        Assert.AreEqual(14f / 17f, iOSDynamicType.TextScaleForCategory("UICTContentSizeCategoryXS"), 0.0001f);
        Assert.AreEqual(15f / 17f, iOSDynamicType.TextScaleForCategory("UIContentSizeCategorySmall"), 0.0001f);
        Assert.AreEqual(19f / 17f, iOSDynamicType.TextScaleForCategory("UICTContentSizeCategoryXL"), 0.0001f);
        Assert.AreEqual(23f / 17f, iOSDynamicType.TextScaleForCategory("UIContentSizeCategoryExtraExtraExtraLarge"), 0.0001f);
    }

    [TestMethod]
    public void AccessibilityCategoriesClampWithinSupportedRange()
    {
        Assert.AreEqual(28f / 17f, iOSDynamicType.TextScaleForCategory("UICTContentSizeCategoryAccessibilityM"), 0.0001f);
        Assert.AreEqual(53f / 17f, iOSDynamicType.TextScaleForCategory("UIContentSizeCategoryAccessibilityExtraExtraExtraLarge"), 0.0001f);
    }
}
