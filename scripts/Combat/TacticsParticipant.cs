using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Core;
using GodotTacticalRpg.Spells;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Combat;

/// <summary>
/// Coordinates turn stages and combat execution across the player and opponent factions.
/// Also serves as the base class for <see cref="TacticsPlayer"/> and <see cref="TacticsOpponent"/>.
/// </summary>
[GlobalClass]
public partial class TacticsParticipant : Node3D
{
    private VfxBaseEffect? _activeSpellEffect;
    private bool _spellCastStarted;

    public TacticsSession? Session { get; private set; }
    public TacticsArena? Arena { get; private set; }
    public TacticsPlayer Player { get; private set; } = null!;
    public TacticsOpponent Opponent { get; private set; } = null!;

    public override void _Ready()
    {
        Arena = GetNodeOrNull<TacticsArena>("%TacticsArena");

        if (GetType() == typeof(TacticsParticipant))
        {
            Player = GetNode<TacticsPlayer>("%TacticsPlayer");
            Opponent = GetNode<TacticsOpponent>("%TacticsOpponent");
        }
    }

    public void BindSession(TacticsSession session)
    {
        Session = session;
        Arena ??= session.Arena ?? GetNodeOrNull<TacticsArena>("%TacticsArena");

        if (GetType() == typeof(TacticsParticipant))
        {
            session.Participant = this;
            Player ??= GetNode<TacticsPlayer>("%TacticsPlayer");
            Opponent ??= GetNode<TacticsOpponent>("%TacticsOpponent");
            Player.BindSession(session);
            Opponent.BindSession(session);
        }

        foreach (Node child in GetChildren())
        {
            if (child is TacticsPawn pawn)
            {
                pawn.Session = session;
            }
        }

        BindSideSession(session);
    }

    protected virtual void BindSideSession(TacticsSession session)
    {
    }

    public virtual bool IsPawnConfigured() => true;

    public void Act(float delta, bool isPlayer)
    {
        if (Session is null)
        {
            return;
        }

        DebugLog.LogNoSpam("participant_turn", isPlayer);

        if (isPlayer)
        {
            HandlePlayerTurn(delta);
        }
        else
        {
            HandleOpponentTurn(delta);
        }
    }

    public void AttackPawn(float delta, bool isPlayer)
    {
        if (Session is null || Session.CurrPawn is null || !GodotObject.IsInstanceValid(Session.CurrPawn))
        {
            return;
        }

        TacticsPawn? target = Session.AttackablePawn;
        bool targetInvalid = target is null
            || !GodotObject.IsInstanceValid(target)
            || target == Session.CurrPawn
            || target.GetParent() == Session.CurrPawn.GetParent()
            || (!target.IsAlive() && !Session.CurrPawn.IsAttacking);

        if (targetInvalid)
        {
            Session.AttackablePawn = null;
            if (isPlayer)
            {
                Session.PlayerStage = PlayerTurnStage.SelectAttackTarget;
                return;
            }

            Session.CurrPawn.CanAttack = false;
            Session.CurrPawn.EndPawnTurn();
            if (Session.DisplayOpponentStats)
            {
                Session.DisplayOpponentStats = false;
            }

            Session.OpponentStage = OpponentTurnStage.ChoosePawn;
            return;
        }

        if (!Session.CurrPawn.AttackTargetPawn(target!, delta))
        {
            return;
        }

        Session.Controls?.SetActionsMenuVisibility(false, target);
        target!.ShowPawnStats(false);
        Session.CameraTarget = Session.CurrPawn;

        Session.AttackablePawn = null;
        if (Session.DisplayOpponentStats)
        {
            Session.DisplayOpponentStats = false;
        }

        if (!isPlayer)
        {
            Session.CurrPawn.EndPawnTurn();
            Session.OpponentStage = OpponentTurnStage.ChoosePawn;
            return;
        }

        Session.PlayerStage = Session.CurrPawn.CanAct()
            ? PlayerTurnStage.ShowActions
            : PlayerTurnStage.SelectPawn;
    }

    public bool CanSideAct(Node3D sideNode)
    {
        foreach (Node child in sideNode.GetChildren())
        {
            if (child is TacticsPawn pawn && pawn.CanAct())
            {
                return true;
            }
        }

        return false;
    }

    public bool HasLivingPawns(Node3D sideNode)
    {
        foreach (Node child in sideNode.GetChildren())
        {
            if (child is TacticsPawn pawn && pawn.IsAlive())
            {
                return true;
            }
        }

        return false;
    }

    public void ResetTurnForSide(Node3D sideNode)
    {
        if (Session is not null)
        {
            if (Session.CurrPawn is not null && GodotObject.IsInstanceValid(Session.CurrPawn))
            {
                Session.CurrPawn.ShowPawnStats(false);
            }

            Session.TurnJustStarted = true;
            Session.PlayerStage = PlayerTurnStage.SelectPawn;
            Session.OpponentStage = OpponentTurnStage.ChoosePawn;
            Session.CurrPawn = null;
            Session.AttackablePawn = null;
            Session.SelectedSpell = null;
            Session.SpellTargetTile = null;
            Session.DisplayOpponentStats = false;
            Session.Controls?.ClearSelection();
        }

        _activeSpellEffect = null;
        _spellCastStarted = false;
        Arena?.ClearAllHighlights();

        bool isPlayerSide = sideNode is TacticsPlayer;
        bool playedTurnStart = false;

        foreach (Node child in sideNode.GetChildren())
        {
            if (child is not TacticsPawn pawn)
            {
                continue;
            }

            pawn.ResetTurn();
            if (!pawn.IsAlive())
            {
                continue;
            }

            pawn.Stats.RestoreMp(10);

            (int hpDelta, string? statusText, bool expired) = pawn.Stats.TickStatus();
            if (hpDelta < 0)
            {
                pawn.ApplyDamage(-hpDelta);
            }
            else if (hpDelta > 0)
            {
                pawn.ApplyHeal(hpDelta);
            }
            else if (!string.IsNullOrEmpty(statusText))
            {
                Session?.Vfx?.SpawnFloatingText(
                    pawn.GlobalPosition + Vector3.Up * 1.6f,
                    statusText,
                    new Color(0.85f, 0.85f, 1.0f),
                    0.85f);
            }

            if (expired && pawn.IsAlive())
            {
                Session?.Vfx?.SyncStatusAura(pawn, StatusEffectType.None);
            }

            if (!playedTurnStart && pawn.IsAlive())
            {
                playedTurnStart = true;
                Session?.Vfx?.PlayTurnStart(pawn.GlobalPosition, isPlayerSide);
            }
        }
    }

    public void SkipTurn()
    {
        if (Player is not null)
        {
            foreach (Node child in Player.GetChildren())
            {
                if (child is TacticsPawn pawn)
                {
                    pawn.EndPawnTurn();
                }
            }
        }

        if (Session is not null)
        {
            if (Session.CurrPawn is not null && GodotObject.IsInstanceValid(Session.CurrPawn))
            {
                Session.CurrPawn.ShowPawnStats(false);
            }

            Session.CurrPawn = null;
            Session.AttackablePawn = null;
            Session.SelectedSpell = null;
            Session.SpellTargetTile = null;
            Session.DisplayOpponentStats = false;
            Session.Controls?.ClearSelection();
            Session.Controls?.SetActionsMenuVisibility(false, null);
            Session.PlayerStage = PlayerTurnStage.SelectPawn;
        }

        _activeSpellEffect = null;
        _spellCastStarted = false;
        Arena?.ClearAllHighlights();
    }

    private void HandlePlayerTurn(float delta)
    {
        if (Session is null)
        {
            return;
        }

        DebugLog.LogNoSpam("turn_stage", Session.PlayerStage);

        if (Session.TurnJustStarted)
        {
            Session.CameraTarget = GetFirstLivingPawn(Player);
            Session.TurnJustStarted = false;
        }

        bool showActionsMenu = Session.PlayerStage is PlayerTurnStage.ShowActions
            or PlayerTurnStage.ShowMovements
            or PlayerTurnStage.SelectLocation
            or PlayerTurnStage.DisplayTargets
            or PlayerTurnStage.SelectAttackTarget
            or PlayerTurnStage.SelectSpell
            or PlayerTurnStage.DisplaySpellTargets
            or PlayerTurnStage.SelectSpellTarget;
        Session.Controls?.SetActionsMenuVisibility(showActionsMenu, Session.CurrPawn);

        switch (Session.PlayerStage)
        {
            case PlayerTurnStage.SelectPawn:
                Session.Controls?.SelectPawn(Player);
                break;
            case PlayerTurnStage.ShowActions:
                Player.ShowAvailablePawnActions();
                break;
            case PlayerTurnStage.ShowMovements:
                Player.ShowAvailableMovements();
                break;
            case PlayerTurnStage.SelectLocation:
                Session.Controls?.SelectNewLocation();
                break;
            case PlayerTurnStage.MovePawn:
                Player.MovePawn();
                break;
            case PlayerTurnStage.DisplayTargets:
                Player.DisplayAttackableTargets();
                break;
            case PlayerTurnStage.SelectAttackTarget:
                Session.Controls?.SelectPawnToAttack();
                break;
            case PlayerTurnStage.Attack:
                AttackPawn(delta, true);
                break;
            case PlayerTurnStage.SelectSpell:
                Session.Controls?.SelectSpell();
                break;
            case PlayerTurnStage.DisplaySpellTargets:
                Player.DisplaySpellTargets();
                break;
            case PlayerTurnStage.SelectSpellTarget:
                Session.Controls?.SelectSpellTarget();
                break;
            case PlayerTurnStage.CastSpell:
                CastActiveSpell(delta, isPlayer: true);
                break;
        }
    }

    private void HandleOpponentTurn(float delta)
    {
        if (Session is null)
        {
            return;
        }

        DebugLog.LogNoSpam("turn_stage", Session.OpponentStage);
        Session.TargetsNode = Player;
        Session.Controls?.SetActionsMenuVisibility(false, null);

        switch (Session.OpponentStage)
        {
            case OpponentTurnStage.ChoosePawn:
                Opponent.ChoosePawn();
                break;
            case OpponentTurnStage.ChaseNearestEnemy:
                Opponent.ChaseNearestEnemy();
                break;
            case OpponentTurnStage.WaitForMovement:
                Opponent.IsPawnDoneMoving();
                break;
            case OpponentTurnStage.ChooseTarget:
                Opponent.ChoosePawnToAttack();
                break;
            case OpponentTurnStage.Attack:
                AttackPawn(delta, false);
                break;
            case OpponentTurnStage.CastSpell:
                CastActiveSpell(delta, isPlayer: false);
                break;
        }
    }

    public void CastActiveSpell(float delta, bool isPlayer)
    {
        if (Session is null || Arena is null)
        {
            return;
        }

        TacticsPawn? caster = Session.CurrPawn;
        SpellDefinition? spell = Session.SelectedSpell;
        TacticsTile? targetTile = Session.SpellTargetTile;

        if (!_spellCastStarted)
        {
            if (caster is null
                || !GodotObject.IsInstanceValid(caster)
                || !caster.IsAlive()
                || spell is null
                || targetTile is null
                || !GodotObject.IsInstanceValid(targetTile))
            {
                FinishSpellCast(caster, isPlayer);
                return;
            }

            _spellCastStarted = true;

            List<TacticsTile> affectedTiles = CollectSpellAffectedTiles(spell, caster, targetTile, isPlayer);
            List<TacticsPawn> affectedUnits = CollectSpellAffectedUnits(spell, caster, affectedTiles);

            var affectedPositions = new List<Vector3>(affectedTiles.Count);
            foreach (TacticsTile tile in affectedTiles)
            {
                affectedPositions.Add(tile.GlobalPosition);
            }

            var targetUnitPositions = new List<Vector3>(affectedUnits.Count);
            foreach (TacticsPawn unit in affectedUnits)
            {
                targetUnitPositions.Add(unit.GlobalPosition);
            }

            if (!isPlayer || !Session.GrimoireMode)
            {
                caster.Stats.SpendMp(spell.MpCost);
            }

            caster.CanAttack = false;
            caster.LookAtDirection(targetTile.GlobalPosition - caster.GlobalPosition);

            Color themeColor = VfxPalettes.Get(spell.Theme).Primary;
            Session.Vfx?.SpawnFloatingText(caster.GlobalPosition + Vector3.Up * 2.0f, spell.Name, themeColor, 1.15f);
            Session.CameraTarget = targetTile;

            if (Session.Vfx is not null)
            {
                _activeSpellEffect = Session.Vfx.PlaySpell(
                    spell,
                    caster.GlobalPosition,
                    targetTile.GlobalPosition,
                    affectedPositions,
                    targetUnitPositions,
                    onImpact: () => ResolveSpellImpact(spell, caster, targetTile, affectedUnits));
            }
            else
            {
                ResolveSpellImpact(spell, caster, targetTile, affectedUnits);
            }
        }

        if (_activeSpellEffect is not null
            && GodotObject.IsInstanceValid(_activeSpellEffect)
            && !_activeSpellEffect.IsFinished)
        {
            return;
        }

        FinishSpellCast(caster, isPlayer);
    }

    private List<TacticsTile> CollectSpellAffectedTiles(
        SpellDefinition spell,
        TacticsPawn caster,
        TacticsTile targetTile,
        bool isPlayer)
    {
        if (spell.AreaShape is SpellAreaShape.AllEnemies or SpellAreaShape.AllAllies)
        {
            Node3D? targetSide = spell.AreaShape == SpellAreaShape.AllEnemies
                ? (isPlayer ? Opponent : Player)
                : (isPlayer ? Player : Opponent);

            var sideTiles = new List<TacticsTile>();
            if (targetSide is not null)
            {
                foreach (Node child in targetSide.GetChildren())
                {
                    if (child is TacticsPawn pawn && pawn.IsAlive())
                    {
                        TacticsTile? pt = pawn.GetTile();
                        if (pt is not null && !sideTiles.Contains(pt))
                        {
                            sideTiles.Add(pt);
                        }
                    }
                }
            }

            if (sideTiles.Count == 0)
            {
                sideTiles.Add(targetTile);
            }

            return sideTiles;
        }

        return Arena!.GetTilesInArea(targetTile, spell.AoeRadius, spell.AreaShape, caster.GetTile());
    }

    private static List<TacticsPawn> CollectSpellAffectedUnits(
        SpellDefinition spell,
        TacticsPawn caster,
        List<TacticsTile> affectedTiles)
    {
        var units = new List<TacticsPawn>();
        Node? casterSide = caster.GetParent();
        bool targetsEnemies = spell.EffectType is SpellEffectType.Damage
            or SpellEffectType.Debuff
            or SpellEffectType.Drain;
        bool targetsAllies = spell.EffectType is SpellEffectType.Heal
            or SpellEffectType.Buff;

        if (!targetsEnemies && !targetsAllies)
        {
            return units;
        }

        foreach (TacticsTile tile in affectedTiles)
        {
            TacticsPawn? occupier = tile.GetTileOccupier();
            if (occupier is null || !GodotObject.IsInstanceValid(occupier) || !occupier.IsAlive())
            {
                continue;
            }

            bool isSameSide = occupier.GetParent() == casterSide;
            if ((targetsEnemies && !isSameSide) || (targetsAllies && isSameSide))
            {
                if (!units.Contains(occupier))
                {
                    units.Add(occupier);
                }
            }
        }

        return units;
    }

    private void ResolveSpellImpact(
        SpellDefinition spell,
        TacticsPawn caster,
        TacticsTile targetTile,
        List<TacticsPawn> affectedUnits)
    {
        if (Session is null)
        {
            return;
        }

        Color themeColor = VfxPalettes.Get(spell.Theme).Primary;
        if (!spell.IsBeneficial && affectedUnits.Count > 0)
        {
            Session.Camera?.AddShake(spell.AoeRadius >= 2 ? 0.16f : 0.10f, 0.22f);
            if (spell.AoeRadius >= 2)
            {
                Session.Camera?.AddFovPunch(-1.8f, 0.22f);
            }
        }

        switch (spell.EffectType)
        {
            case SpellEffectType.Damage:
                foreach (TacticsPawn unit in affectedUnits)
                {
                    if (!GodotObject.IsInstanceValid(unit) || !unit.IsAlive())
                    {
                        continue;
                    }

                    unit.ApplyDamage(spell.Power, themeColor);
                    if (spell.StatusApplied != StatusEffectType.None && unit.IsAlive())
                    {
                        unit.ApplyStatusEffect(spell.StatusApplied, spell.StatusDuration);
                    }
                }
                break;

            case SpellEffectType.Drain:
                int totalDealt = 0;
                foreach (TacticsPawn unit in affectedUnits)
                {
                    if (!GodotObject.IsInstanceValid(unit) || !unit.IsAlive())
                    {
                        continue;
                    }

                    int beforeHp = unit.Stats.CurrHealth;
                    unit.ApplyDamage(spell.Power, themeColor);
                    totalDealt += Mathf.Max(0, beforeHp - unit.Stats.CurrHealth);
                    if (spell.StatusApplied != StatusEffectType.None && unit.IsAlive())
                    {
                        unit.ApplyStatusEffect(spell.StatusApplied, spell.StatusDuration);
                    }
                }

                if (totalDealt > 0 && GodotObject.IsInstanceValid(caster) && caster.IsAlive())
                {
                    caster.ApplyHeal(Mathf.Max(1, totalDealt / 2));
                }
                break;

            case SpellEffectType.Heal:
                foreach (TacticsPawn unit in affectedUnits)
                {
                    if (!GodotObject.IsInstanceValid(unit) || !unit.IsAlive())
                    {
                        continue;
                    }

                    unit.ApplyHeal(spell.Power);
                    if (spell.StatusApplied != StatusEffectType.None)
                    {
                        unit.ApplyStatusEffect(spell.StatusApplied, spell.StatusDuration);
                    }
                }
                break;

            case SpellEffectType.Buff:
            case SpellEffectType.Debuff:
                foreach (TacticsPawn unit in affectedUnits)
                {
                    if (!GodotObject.IsInstanceValid(unit) || !unit.IsAlive())
                    {
                        continue;
                    }

                    if (spell.EffectType == SpellEffectType.Debuff && spell.Power > 0)
                    {
                        unit.ApplyDamage(spell.Power, themeColor);
                    }

                    if (spell.StatusApplied != StatusEffectType.None && unit.IsAlive())
                    {
                        unit.ApplyStatusEffect(spell.StatusApplied, spell.StatusDuration);
                    }
                }
                break;

            case SpellEffectType.Teleport:
                if (GodotObject.IsInstanceValid(caster)
                    && caster.IsAlive()
                    && GodotObject.IsInstanceValid(targetTile)
                    && !targetTile.IsTaken())
                {
                    caster.GlobalPosition = targetTile.GlobalPosition;
                    caster.Center();
                    caster.Character.FlashColor(VfxPalettes.Get(spell.Theme).Core, 0.3f);
                }
                break;
        }
    }

    private void FinishSpellCast(TacticsPawn? caster, bool isPlayer)
    {
        _activeSpellEffect = null;
        _spellCastStarted = false;

        if (Session is null)
        {
            return;
        }

        Session.SelectedSpell = null;
        Session.SpellTargetTile = null;
        if (Session.DisplayOpponentStats)
        {
            Session.DisplayOpponentStats = false;
        }

        Arena?.ClearAllHighlights();

        if (isPlayer)
        {
            Session.CameraTarget = caster;
            Session.PlayerStage = caster is not null && GodotObject.IsInstanceValid(caster) && caster.CanAct()
                ? PlayerTurnStage.ShowActions
                : PlayerTurnStage.SelectPawn;
        }
        else
        {
            if (caster is not null && GodotObject.IsInstanceValid(caster))
            {
                caster.EndPawnTurn();
            }

            Session.OpponentStage = OpponentTurnStage.ChoosePawn;
        }
    }

    private static TacticsPawn? GetFirstLivingPawn(Node3D sideNode)
    {
        foreach (Node child in sideNode.GetChildren())
        {
            if (child is TacticsPawn pawn && pawn.IsAlive())
            {
                return pawn;
            }
        }

        return null;
    }
}
