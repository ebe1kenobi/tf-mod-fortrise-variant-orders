using FortRise;

namespace TFModFortRiseVariantOrders
{
  public class Variants : IRegisterable
  {
    public static IVariantEntry Orders = null!;

    /// <summary>Le libelle de la case, seul repere fiable pour la reconnaitre.</summary>
    public const string TITLE = "Orders";

    public static void Register(IModContent content, IModRegistry registry)
    {
      Orders = registry.Variants.RegisterVariant(TITLE, new()
      {
        Header = "EBE1 MODS",
        Title = TITLE,
        Flags = CustomVariantFlags.None,
        Icon = TextureRegistry.Icon
      });
    }
  }
}
