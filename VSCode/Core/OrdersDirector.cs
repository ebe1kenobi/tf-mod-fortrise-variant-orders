using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseVariantOrders
{
  /// <summary>
  /// Le chef d'orchestre des ordres simultanes, un par manche.
  ///
  /// Le cycle : PRET (la tour se fige) -> PLAN (chaque humain joue ses ordres avec un
  /// fantome, seul contre le monde fige ; tout ce que le fantome lit de la manette est
  /// enregistre) -> GO (les fantomes s'effacent, leurs trajets restent) -> ACTION (le
  /// monde repart, chaque archer rejoue exactement son enregistrement) -> PRET...
  ///
  /// Le gel ne touche pas au jeu : chaque entite est simplement rendue inactive, et tout
  /// ce qui n'est pas du decor cesse d'etre collidable - un fantome ne ramasse rien, ne
  /// touche personne et ne peut pas mourir. Seuls les fantomes, leurs fleches et ce chef
  /// d'orchestre restent actifs. Les bots ne planifient pas : ils jouent en direct
  /// pendant l'action.
  /// </summary>
  internal class OrdersDirector : LevelEntity
  {
    internal enum Phase { Waiting, Ready, Plan, Go, Action, Off }

    internal static OrdersDirector Current;

    private const int ReadyFrames = 40;
    private const int GoFrames = 30;

    internal const float GhostOpacity = 0.55f;

    internal Phase State { get; private set; } = Phase.Waiting;

    /// <summary>Images restantes dans la phase en cours (en images de fantome pendant le plan).</summary>
    internal int Timer { get; private set; }

    /// <summary>Longueur de la phase en cours, pour la barre du HUD.</summary>
    internal int Length { get; private set; } = 1;

    /// <summary>Vrai les images ou les fantomes avancent (plan au ralenti).</summary>
    internal bool GhostTick { get; private set; }

    private float ghostClock;

    private readonly Dictionary<int, Player> ghosts = new Dictionary<int, Player>();
    private readonly Dictionary<int, Player> originals = new Dictionary<int, Player>();
    private readonly Dictionary<int, List<InputState>> recordings = new Dictionary<int, List<InputState>>();
    private readonly Dictionary<int, int> cursors = new Dictionary<int, int>();
    private readonly Dictionary<int, List<Vector2>> paths = new Dictionary<int, List<Vector2>>();
    private readonly Dictionary<int, Color> colors = new Dictionary<int, Color>();
    private readonly HashSet<Player> ghostSet = new HashSet<Player>();

    private readonly List<Entity> frozenActive = new List<Entity>();
    private readonly List<Entity> frozenCollidable = new List<Entity>();
    private bool frozen;

    private OrdersHud hud;

    public OrdersDirector() : base(Vector2.Zero)
    {
      Depth = -400000;
      ScreenWrap = false;
    }

    private static int OrderFrames => Math.Max(1, TFModFortRiseVariantOrdersModule.Settings.seconds) * 60;

    public override void Added()
    {
      base.Added();
      Current = this;
      hud = new OrdersHud(this);
      Level.Add(hud);
    }

    internal bool Owns(Scene scene)
    {
      return ReferenceEquals(Current, this) && ReferenceEquals(Scene, scene);
    }

    internal bool IsGhost(Player player)
    {
      return ghostSet.Contains(player);
    }

    internal bool IsGhostArrow(Arrow arrow)
    {
      return arrow.Owner is Player p && ghostSet.Contains(p);
    }

    public override void Update()
    {
      base.Update();

      if (Level.Ending)
      {
        if (State != Phase.Off)
        {
          Shutdown();
        }
        return;
      }

      switch (State)
      {
        case Phase.Waiting:
          // On attend la fin de l'intro de manche : plus aucun archer fige.
          Timer++;
          if (Timer > 30 && NobodyFrozen())
          {
            StartReady();
          }
          break;

        case Phase.Ready:
          if (--Timer <= 0)
          {
            StartPlan();
          }
          break;

        case Phase.Plan:
          ghostClock += TFModFortRiseVariantOrdersModule.Settings.planSpeed / 100f;
          GhostTick = ghostClock >= 1f;
          if (GhostTick)
          {
            ghostClock -= 1f;
            TracePaths();
            if (--Timer <= 0)
            {
              EndPlan();
            }
          }
          break;

        case Phase.Go:
          if (--Timer <= 0)
          {
            StartAction();
          }
          break;

        case Phase.Action:
          if (--Timer <= 0)
          {
            StartReady();
          }
          break;
      }
    }

    private bool NobodyFrozen()
    {
      foreach (Entity e in Level[GameTags.Player])
      {
        if (e is Player p && !p.Dead && p.State == Player.PlayerStates.Frozen)
        {
          return false;
        }
      }
      return true;
    }

    // ---- Les phases --------------------------------------------------------------

    private void StartReady()
    {
      Freeze();
      State = Phase.Ready;
      Timer = Length = ReadyFrames;
      Play(Sounds.sfx_trainingStartLevelWhoosh1);
    }

    private void StartPlan()
    {
      recordings.Clear();
      cursors.Clear();
      paths.Clear();
      originals.Clear();

      foreach (Entity e in new List<Entity>(Level[GameTags.Player]))
      {
        if (e is Player p && !p.Dead && !IsBot(p.PlayerIndex) && !originals.ContainsKey(p.PlayerIndex))
        {
          SpawnGhost(p);
        }
      }

      State = Phase.Plan;
      Timer = Length = OrderFrames;
      ghostClock = 1f;
    }

    private void EndPlan()
    {
      foreach (Entity e in new List<Entity>(Level[GameTags.Arrow]))
      {
        if (e is Arrow a && IsGhostArrow(a))
        {
          a.RemoveSelf();
        }
      }

      foreach (Player g in ghosts.Values)
      {
        g.RemoveSelf();
      }
      ghosts.Clear();
      ghostSet.Clear();

      State = Phase.Go;
      Timer = Length = GoFrames;
      Play(Sounds.sfx_trainingStartLevelStone);
    }

    private void StartAction()
    {
      Unfreeze();
      State = Phase.Action;
      Timer = Length = OrderFrames;
    }

    /// <summary>La manche se termine : tout repart en direct, et on ne s'en mele plus.</summary>
    private void Shutdown()
    {
      if (ghosts.Count > 0)
      {
        foreach (Player g in ghosts.Values)
        {
          g.RemoveSelf();
        }
        ghosts.Clear();
        ghostSet.Clear();
      }
      Unfreeze();
      recordings.Clear();
      originals.Clear();
      State = Phase.Off;
    }

    // ---- Fantomes, enregistrement, relecture ---------------------------------------

    /// <summary>
    /// Un humain se reconnait a sa manette : celles du jeu sont dans l'espace de noms
    /// TowerFall, celle d'un bot (LoaderAI) dans celui de son mod.
    /// </summary>
    internal static bool IsBot(int index)
    {
      PlayerInput input = index >= 0 && index < TFGame.PlayerInputs.Length ? TFGame.PlayerInputs[index] : null;
      string ns = input?.GetType().Namespace ?? "";
      return input != null && !ns.StartsWith("TowerFall") && !ns.StartsWith("Monocle");
    }

    /// <summary>
    /// Le fantome : un vrai archer, au meme endroit, a la meme vitesse, avec une COPIE de
    /// son carquois - sinon ses tirs videraient celui de l'original. Il est rendu
    /// invisible a la maniere du jeu, ce qui le dessine en transparence.
    /// </summary>
    private void SpawnGhost(Player p)
    {
      try
      {
        var inventory = new PlayerInventory(p.HasShield, p.HasWings, p.HasSpeedBoots, false, new ArrowList(p.Arrows));
        var g = new Player(p.PlayerIndex, p.Position, p.TeamColor, p.TeamColor, inventory, p.HatState, false, false, false);
        g.Speed = p.Speed;
        // Facing a un setter prive.
        AccessTools.Property(typeof(Player), nameof(Player.Facing))?.SetValue(g, p.Facing);
        g.Invisible = true;
        g.InvisOpacity = GhostOpacity;
        Level.Add(g);

        ghosts[p.PlayerIndex] = g;
        ghostSet.Add(g);
        originals[p.PlayerIndex] = p;
        recordings[p.PlayerIndex] = new List<InputState>();
        paths[p.PlayerIndex] = new List<Vector2> { p.Center };
        colors[p.PlayerIndex] = ArcherData.GetColorA(p.PlayerIndex, p.TeamColor);
      }
      catch (Exception e)
      {
        Logger.Info("[Orders] fantome : " + e.Message);
      }
    }

    internal void Record(Player ghost, InputState state)
    {
      if (State == Phase.Plan && recordings.TryGetValue(ghost.PlayerIndex, out List<InputState> list) && list.Count < OrderFrames)
      {
        list.Add(state);
      }
    }

    /// <summary>
    /// L'ordre de cette image pour un archer qui le rejoue. Faux pour un bot, ou pour un
    /// archer apparu depuis le plan (reapparition) : celui-la joue en direct.
    /// </summary>
    internal bool TryReplay(Player player, out InputState state)
    {
      state = default;
      if (State != Phase.Action || !originals.TryGetValue(player.PlayerIndex, out Player original)
          || !ReferenceEquals(original, player) || !recordings.TryGetValue(player.PlayerIndex, out List<InputState> list))
      {
        return false;
      }

      cursors.TryGetValue(player.PlayerIndex, out int at);
      cursors[player.PlayerIndex] = at + 1;
      if (at < list.Count)
      {
        state = list[at];
      }
      return true;
    }

    private void TracePaths()
    {
      foreach (KeyValuePair<int, Player> kv in ghosts)
      {
        if (paths.TryGetValue(kv.Key, out List<Vector2> path))
        {
          path.Add(kv.Value.Center);
        }
      }
    }

    // ---- Le gel ------------------------------------------------------------------

    private void Freeze()
    {
      if (frozen)
      {
        return;
      }
      frozen = true;

      foreach (Layer layer in Level.Layers.Values)
      {
        foreach (Entity e in layer.Entities)
        {
          if (ReferenceEquals(e, this) || ReferenceEquals(e, hud))
          {
            continue;
          }

          if (e.Active)
          {
            e.Active = false;
            frozenActive.Add(e);
          }

          // Le decor (solides, plateformes traversables) reste : les fantomes s'y posent.
          if (e.Collidable && !(e is Platform))
          {
            e.Collidable = false;
            frozenCollidable.Add(e);
          }
        }
      }
    }

    private void Unfreeze()
    {
      if (!frozen)
      {
        return;
      }
      frozen = false;

      foreach (Entity e in frozenActive)
      {
        e.Active = true;
      }
      foreach (Entity e in frozenCollidable)
      {
        e.Collidable = true;
      }
      frozenActive.Clear();
      frozenCollidable.Clear();
    }

    private static void Play(SFX sfx)
    {
      try
      {
        sfx?.Play(160f, 1f);
      }
      catch (Exception)
      {
        // Un son manquant n'arrete pas la manche.
      }
    }

    // ---- Les trajets prevus -------------------------------------------------------

    public override void Render()
    {
      if (!TFModFortRiseVariantOrdersModule.Settings.showPaths || paths.Count == 0)
      {
        return;
      }

      // Pendant l'action, les trajets prevus s'estompent : on compare le plan et la realite.
      float alpha = State == Phase.Action ? 0.25f + 0.6f * Timer / (float)Math.Max(1, Length)
          : State == Phase.Plan || State == Phase.Go ? 0.9f : 0f;
      if (alpha <= 0f)
      {
        return;
      }

      foreach (KeyValuePair<int, List<Vector2>> kv in paths)
      {
        Color c = colors.TryGetValue(kv.Key, out Color col) ? col : Color.White;
        List<Vector2> path = kv.Value;
        for (int i = 0; i < path.Count; i += 2)
        {
          Vector2 p = path[i];
          Draw.Rect((float)Math.Floor(p.X), (float)Math.Floor(p.Y), 1f, 1f, c * alpha);
        }

        if (path.Count > 1 && State != Phase.Plan)
        {
          // Le point d'arrivee : une petite croix.
          Vector2 end = path[path.Count - 1];
          Draw.Rect(end.X - 2f, end.Y, 5f, 1f, c * alpha);
          Draw.Rect(end.X, end.Y - 2f, 1f, 5f, c * alpha);
        }
      }
    }
  }

  /// <summary>Le bandeau de phase et sa barre, sur la couche du HUD (coordonnees d'ecran).</summary>
  internal class OrdersHud : LevelEntity
  {
    private readonly OrdersDirector director;

    public OrdersHud(OrdersDirector director) : base(Vector2.Zero)
    {
      this.director = director;
      LayerIndex = 3;
      ScreenWrap = false;
    }

    public override void Render()
    {
      string text;
      Color color;
      switch (director.State)
      {
        case OrdersDirector.Phase.Ready:
          text = "PLAN YOUR MOVES";
          color = Color.White;
          break;
        case OrdersDirector.Phase.Plan:
          text = "PLAN";
          color = new Color(120, 200, 255);
          break;
        case OrdersDirector.Phase.Go:
          text = "GO!";
          color = new Color(255, 220, 90);
          break;
        case OrdersDirector.Phase.Action:
          text = "";
          color = new Color(255, 120, 90);
          break;
        default:
          return;
      }

      if (text.Length > 0)
      {
        Draw.OutlineTextCentered(TFGame.Font, text, new Vector2(160f, 20f), color, 2f);
      }

      float t = director.Timer / (float)Math.Max(1, director.Length);
      Draw.Rect(100f, 4f, 120f, 3f, Color.Black * 0.6f);
      Draw.Rect(100f, 4f, 120f * t, 3f, color);
    }
  }
}
