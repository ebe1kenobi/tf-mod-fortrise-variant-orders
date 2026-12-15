using System;
using FortRise;
using Microsoft.Extensions.Logging;
using TowerFall;

namespace TFModFortRiseVariantOrders
{
  public class TFModFortRiseVariantOrdersModule : Mod
  {
    public static TFModFortRiseVariantOrdersModule Instance;

    private static Type[] Registerables = [
        typeof(TextureRegistry),
        typeof(Variants)
    ];

    internal Type[] Hookables = [
        typeof(OrdersRules),
        typeof(MyVariantToggle),
    ];

    public static TFModFortRiseVariantOrdersSettings Settings => Instance.GetSettings<TFModFortRiseVariantOrdersSettings>()!;

    public TFModFortRiseVariantOrdersModule(IModContent content, IModuleContext context, ILogger logger) : base(content, context, logger)
    {
      Instance = this;
      TFModFortRiseVariantOrders.Logger.Init(logger);

      // Chaque accrochage est garde : un patch rate au demarrage ne doit pas emporter
      // le jeu entier, seulement la variante.
      foreach (var hookable in Hookables)
      {
        try
        {
          hookable.GetMethod(nameof(IHookable.Load))!.Invoke(null, [context.Harmony]);
        }
        catch (Exception e)
        {
          TFModFortRiseVariantOrders.Logger.Info($"[Hooks] {hookable.Name} : {e.InnerException?.Message ?? e.Message}");
        }
      }

      foreach (var registerable in Registerables)
      {
        registerable.GetMethod(nameof(IRegisterable.Register))!.Invoke(null, [content, context.Registry]);
      }
    }

    /// <summary>
    /// Ecrit les reglages sur-le-champ : FortRise ne les enregistre qu'en quittant son
    /// ecran d'options. SaveSettings est protegee, d'ou la reflexion.
    /// </summary>
    public static void SaveSettingsNow()
    {
      if (Instance == null)
      {
        return;
      }

      try
      {
        var method = typeof(Mod).GetMethod("SaveSettings",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method?.Invoke(Instance, null);
      }
      catch (Exception e)
      {
        TFModFortRiseVariantOrders.Logger.Info($"[Settings] sauvegarde immediate impossible : {e.Message}");
      }
    }

    public override ModuleSettings CreateSettings()
    {
      return new TFModFortRiseVariantOrdersSettings();
    }

    public static bool Activated(MatchSettings matchSettings)
    {
      try
      {
        return (matchSettings?.Variants != null && Variants.Orders.IsActive(matchSettings.Variants)) || Settings.activated;
      }
      catch (Exception)
      {
        return false;
      }
    }
  }
}
