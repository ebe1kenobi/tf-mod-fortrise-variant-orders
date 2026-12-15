using FortRise;

namespace TFModFortRiseVariantOrders;

public class TextureRegistry : IRegisterable
{
  public static ISubtextureEntry Icon { get; private set; } = null!;

  public static void Register(IModContent content, IModRegistry registry)
  {
    Icon = registry.Subtextures.RegisterTexture(content.Root.GetRelativePath("Content/Atlas/orders_icon.png"));
  }
}
