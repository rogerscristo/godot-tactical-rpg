namespace GodotTacticalRpg.Core;

/// <summary>
/// Stages of a player's tactical turn state machine.
/// </summary>
public enum PlayerTurnStage
{
    SelectPawn = 0,
    ShowActions = 1,
    ShowMovements = 2,
    SelectLocation = 3,
    MovePawn = 4,
    DisplayTargets = 5,
    SelectAttackTarget = 6,
    Attack = 7,
    SelectSpell = 8,
    DisplaySpellTargets = 9,
    SelectSpellTarget = 10,
    CastSpell = 11
}

/// <summary>
/// Stages of an AI opponent's tactical turn state machine.
/// </summary>
public enum OpponentTurnStage
{
    ChoosePawn = 0,
    ChaseNearestEnemy = 1,
    WaitForMovement = 2,
    ChooseTarget = 3,
    Attack = 4,
    CastSpell = 5
}
