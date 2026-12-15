using FortRise;

namespace TFModFortRiseVariantOrders
{
  public class TFModFortRiseVariantOrdersSettings : ModuleSettings
  {
    public override void Create(ISettingsCreate settings)
    {
      settings.CreateOnOff("Variant activated even \n\nwhen variant is not selected", activated, (x) => activated = x);
      settings.CreateNumber("Order length (seconds)", seconds, (x) => seconds = x, 1, 4);
      settings.CreateNumber("Plan speed (%)", planSpeed, (x) => planSpeed = x, 25, 100);
      settings.CreateOnOff("Show planned paths", showPaths, (x) => showPaths = x);
    }

    public bool activated { get; set; } = false;

    // Deux secondes d'ordres : assez pour un saut, un tir et une esquive.
    public int seconds { get; set; } = 2;

    // Le fantome se joue au ralenti pour viser plus juste : a 50 %, deux secondes
    // d'ordres se planifient en quatre. Les ordres, eux, se rejouent a vitesse normale.
    public int planSpeed { get; set; } = 100;

    public bool showPaths { get; set; } = true;
  }
}
