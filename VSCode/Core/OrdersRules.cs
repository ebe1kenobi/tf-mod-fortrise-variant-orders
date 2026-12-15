using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using FortRise;
using HarmonyLib;
using Monocle;
using TowerFall;

namespace TFModFortRiseVariantOrders
{
  /// <summary>
  /// Les accroches des ordres simultanes.
  ///
  /// Le coeur est la lecture de la manette. <c>Player.Update</c> fait
  /// <c>input = TFGame.PlayerInputs[PlayerIndex].GetState()</c> : la manette est lue par
  /// numero de joueur, pas par archer, et l'original comme son fantome partagent ce
  /// numero. Un transpileur remplace donc cet appel par <see cref="Read"/>, qui sait
  /// QUEL archer est en train de se mettre a jour (<see cref="updating"/>, pose en
  /// prefixe) : le fantome lit la vraie manette et l'enregistre, l'archer qui rejoue ses
  /// ordres recoit l'enregistrement, tous les autres lisent la manette comme avant.
  /// </summary>
  public class OrdersRules : IHookable
  {
    private static Player updating;

    public static void Load(IHarmony harmony)
    {
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Level), nameof(Level.Begin)),
          postfix: new HarmonyMethod(Level_Begin_patch)
      );
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Player), nameof(Player.Update)),
          prefix: new HarmonyMethod(Player_Update_prefix),
          finalizer: new HarmonyMethod(Player_Update_finalizer),
          transpiler: new HarmonyMethod(Player_Update_transpiler)
      );
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Arrow), nameof(Arrow.Update)),
          prefix: new HarmonyMethod(Arrow_Update_prefix)
      );
    }

    /// <summary>Versus seulement : Quest, Dark World et Trials ne sont pas faits pour.</summary>
    internal static bool Orders(Level level)
    {
      try
      {
        MatchSettings settings = level?.Session?.MatchSettings;
        return settings != null
            && settings.Mode != Modes.Quest
            && settings.Mode != Modes.DarkWorld
            && settings.Mode != Modes.Trials
            && TFModFortRiseVariantOrdersModule.Activated(settings);
      }
      catch (Exception)
      {
        return false;
      }
    }

    public static void Level_Begin_patch(Level __instance)
    {
      if (!Orders(__instance))
      {
        return;
      }

      try
      {
        __instance.Add(new OrdersDirector());
      }
      catch (Exception e)
      {
        Logger.Info("[Orders] chef d'orchestre : " + e.Message);
      }
    }

    private static OrdersDirector DirectorFor(Scene scene)
    {
      OrdersDirector d = OrdersDirector.Current;
      return d != null && d.Owns(scene) ? d : null;
    }

    /// <summary>
    /// Retient l'archer qui se met a jour. Un fantome ne touche personne : il est remis
    /// non collidable a chaque image (le jeu ou un autre mod pourrait le rallumer), et
    /// pendant un plan au ralenti il saute les images ou le temps des fantomes n'avance pas.
    /// </summary>
    public static bool Player_Update_prefix(Player __instance, out Player __state)
    {
      __state = updating;
      updating = __instance;

      OrdersDirector d = DirectorFor(__instance.Scene);
      if (d != null && d.IsGhost(__instance))
      {
        __instance.Collidable = false;
        return d.GhostTick;
      }
      return true;
    }

    public static Exception Player_Update_finalizer(Player __instance, Player __state, Exception __exception)
    {
      updating = __state;

      // La transparence du fantome : celle de l'invisibilite du jeu tombe a 0,2 et on ne
      // le voyait presque plus. Le jeu la refait glisser a chaque image, on la repose apres.
      OrdersDirector d = DirectorFor(__instance.Scene);
      if (d != null && d.IsGhost(__instance))
      {
        __instance.InvisOpacity = OrdersDirector.GhostOpacity;
      }
      return __exception;
    }

    public static IEnumerable<CodeInstruction> Player_Update_transpiler(IEnumerable<CodeInstruction> instructions)
    {
      var getState = AccessTools.Method(typeof(PlayerInput), nameof(PlayerInput.GetState));
      var read = AccessTools.Method(typeof(OrdersRules), nameof(Read));
      int replaced = 0;

      foreach (CodeInstruction ins in instructions)
      {
        if (ins.Calls(getState))
        {
          ins.opcode = OpCodes.Call;
          ins.operand = read;
          replaced++;
        }
        yield return ins;
      }

      if (replaced != 1)
      {
        Logger.Info($"[Orders] lecture de la manette : {replaced} appel(s) remplace(s), 1 attendu");
      }
    }

    /// <summary>Ce que l'archer en cours de mise a jour lit de sa manette cette image.</summary>
    public static InputState Read(PlayerInput input)
    {
      Player player = updating;
      OrdersDirector d = player != null ? DirectorFor(player.Scene) : null;
      if (d == null)
      {
        return input.GetState();
      }

      if (d.IsGhost(player))
      {
        InputState live = input.GetState();
        d.Record(player, live);
        return live;
      }

      if (d.TryReplay(player, out InputState order))
      {
        return order;
      }

      return input.GetState();
    }

    /// <summary>Les fleches d'un fantome suivent son temps : ralenties avec lui.</summary>
    public static bool Arrow_Update_prefix(Arrow __instance)
    {
      OrdersDirector d = DirectorFor(__instance.Scene);
      return d == null || d.State != OrdersDirector.Phase.Plan || !d.IsGhostArrow(__instance) || d.GhostTick;
    }
  }
}
