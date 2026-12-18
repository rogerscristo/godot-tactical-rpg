using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Combat;
using GodotTacticalRpg.Core;
using GodotTacticalRpg.Spells;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Optional CLI-driven GPU showcase capture harness activated only when
/// <c>-- --vfx-showcase=&lt;dir&gt;</c> is supplied on the command line.
/// </summary>
public partial class VfxShowcaseRunner : Node
{
    private const int WarmupFrames = 14;
    private const int SettleFramesAfterSeek = 10;

    private readonly List<SpellDefinition> _queue = new();
    private string _outputDir = string.Empty;
    private Main _main = null!;
    private TacticsSession _session = null!;
    private Label? _bannerLabel;
    private CanvasLayer? _overlayLayer;
    private VfxBaseEffect? _currentEffect;
    private TacticsTile? _casterTile;
    private TacticsTile? _targetTile;
    private Vector3 _casterPos;
    private Vector3 _targetPos;
    private int _index = -1;
    private int _frameCounter;
    private int _warmupCounter;
    private bool _levelLoaded;
    private int _customCount;
    private int _fallbackCount;

    public static bool TryAttach(Main main)
    {
        string[] args = OS.GetCmdlineUserArgs();
        string? outDir = null;
        string? batchSpec = null;
        string? idsSpec = null;

        foreach (string arg in args)
        {
            if (arg.StartsWith("--vfx-showcase=", StringComparison.Ordinal))
            {
                outDir = arg.Substring("--vfx-showcase=".Length).Trim();
            }
            else if (arg.StartsWith("--vfx-batch=", StringComparison.Ordinal))
            {
                batchSpec = arg.Substring("--vfx-batch=".Length).Trim();
            }
            else if (arg.StartsWith("--vfx-ids=", StringComparison.Ordinal))
            {
                idsSpec = arg.Substring("--vfx-ids=".Length).Trim();
            }
        }

        if (string.IsNullOrWhiteSpace(outDir))
        {
            return false;
        }

        VfxShowcaseRunner runner = new()
        {
            Name = "VfxShowcaseRunner",
            _outputDir = outDir,
            _main = main,
            _session = main.Session
        };
        runner.BuildQueue(batchSpec, idsSpec);
        main.AddChild(runner);
        return true;
    }

    public override void _Ready()
    {
        Directory.CreateDirectory(_outputDir);
        CreateBannerOverlay();
        _main.LoadLevel("test");
        _levelLoaded = true;
    }

    public override void _Process(double delta)
    {
        if (!_levelLoaded)
        {
            return;
        }

        if (_warmupCounter < WarmupFrames)
        {
            _warmupCounter++;
            if (_warmupCounter == WarmupFrames)
            {
                PrepareStage();
                StartNextSpell();
            }

            return;
        }

        if (_currentEffect is null || !GodotObject.IsInstanceValid(_currentEffect))
        {
            StartNextSpell();
            return;
        }

        _frameCounter++;
        if (_frameCounter >= SettleFramesAfterSeek && _currentEffect.Elapsed >= _currentEffect.ImpactTime + 0.14f)
        {
            CaptureCurrentSpell();
            CleanupCurrentEffect();
            StartNextSpell();
        }
    }

    private void BuildQueue(string? batchSpec, string? idsSpec)
    {
        _queue.Clear();

        if (!string.IsNullOrWhiteSpace(idsSpec))
        {
            foreach (string raw in idsSpec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                SpellDefinition? spell = SpellBook.GetById(raw);
                if (spell is not null)
                {
                    _queue.Add(spell);
                }
            }

            return;
        }

        IReadOnlyList<SpellDefinition> all = SpellBook.All;
        int start = 0;
        int end = all.Count;

        if (!string.IsNullOrWhiteSpace(batchSpec))
        {
            string[] parts = batchSpec.Split(':');
            if (parts.Length == 2
                && int.TryParse(parts[0], out int parsedStart)
                && int.TryParse(parts[1], out int parsedEnd))
            {
                start = Mathf.Clamp(parsedStart, 0, all.Count);
                end = Mathf.Clamp(parsedEnd, start, all.Count);
            }
        }

        for (int i = start; i < end; i++)
        {
            _queue.Add(all[i]);
        }
    }

    private void PrepareStage()
    {
        if (_session.Arena is null)
        {
            return;
        }

        _session.Arena.ClearAllHighlights();
        _session.Controls?.SetActionsMenuVisibility(false, null);

        // Pick two well-framed interior plateau tiles ~3.1m apart away from cliff dropoffs.
        _casterTile = FindClosestTile(new Vector3(-0.5f, 2.5f, -5.5f)) ?? _session.Arena.Tiles.FirstOrDefault();
        _targetTile = FindClosestTile(new Vector3(2.5f, 2.5f, -4.5f)) ?? _session.Arena.Tiles.LastOrDefault();

        _casterPos = _casterTile?.GlobalPosition ?? new Vector3(0.5f, 2.5f, -3.5f);
        _targetPos = _targetTile?.GlobalPosition ?? new Vector3(3.5f, 2.5f, -4.5f);

        // Position one opponent pawn right at _targetPos so targets are visually present inside impacts.
        if (_session.Participant?.Opponent is { } opponent)
        {
            foreach (Node child in opponent.GetChildren())
            {
                if (child is TacticsPawn enemy && enemy.IsAlive())
                {
                    enemy.GlobalPosition = _targetPos;
                    enemy.Center();
                    break;
                }
            }
        }

        // Position one player pawn cleanly at _casterPos.
        if (_session.Participant?.Player is { } player)
        {
            foreach (Node child in player.GetChildren())
            {
                if (child is TacticsPawn hero && hero.IsAlive())
                {
                    hero.GlobalPosition = _casterPos;
                    hero.Center();
                    hero.LookAtDirection(_targetPos - _casterPos);
                    break;
                }
            }
        }

        // Frame camera smoothly centered between caster and target with crisp mid-close framing.
        if (_session.Camera is not null)
        {
            Vector3 midpoint = (_casterPos + _targetPos) * 0.5f + new Vector3(0.0f, 0.85f, 0.0f);
            _session.CameraTarget = null;
            _session.Camera.GlobalPosition = midpoint;
            _session.Camera.ZoomCamera(1.5f);
        }
    }

    private void StartNextSpell()
    {
        _index++;
        if (_index >= _queue.Count)
        {
            GD.Print($"[VfxShowcase] Completed {_queue.Count} captures ({_customCount} custom, {_fallbackCount} fallback) -> {_outputDir}");
            GetTree().Quit(0);
            return;
        }

        SpellDefinition spell = _queue[_index];
        bool isCustom = VfxRegistry.HasCustomEffect(spell.VfxId);
        if (isCustom)
        {
            _customCount++;
        }
        else
        {
            _fallbackCount++;
            GD.PushWarning($"[VfxShowcase] Spell '{spell.Id}' fell back to FallbackSpellVfx.");
        }

        bool isSelfCentered = spell.TargetType == SpellTargetType.Self
            || (spell.TargetType == SpellTargetType.Ally && spell.Range == 0);
        TacticsTile? centerTile = isSelfCentered ? _casterTile : _targetTile;
        Vector3 effectiveTarget = isSelfCentered ? _casterPos : _targetPos;

        List<Vector3> affected = new();
        if (_session.Arena is not null && centerTile is not null)
        {
            List<TacticsTile> aoeTiles = _session.Arena.GetTilesInArea(
                centerTile,
                Mathf.Max(spell.AoeRadius, spell.AreaShape == SpellAreaShape.Single ? 0 : 1),
                spell.AreaShape is SpellAreaShape.AllEnemies or SpellAreaShape.AllAllies
                    ? SpellAreaShape.Diamond
                    : spell.AreaShape,
                _casterTile);

            foreach (TacticsTile t in aoeTiles)
            {
                affected.Add(t.GlobalPosition);
            }
        }

        if (affected.Count == 0)
        {
            affected.Add(effectiveTarget);
        }
        VfxManager? vfx = _session.Vfx;
        if (vfx is null)
        {
            GetTree().Quit(1);
            return;
        }

        if (_session.Camera is not null)
        {
            Vector3 midpoint = (_casterPos + effectiveTarget) * 0.5f + new Vector3(0.0f, 0.85f, 0.0f);
            _session.CameraTarget = null;
            _session.Camera.GlobalPosition = midpoint;
        }

        _currentEffect = vfx.PlaySpell(
            spell,
            _casterPos,
            effectiveTarget,
            affected,
            new[] { effectiveTarget });

        // Seek slightly before ImpactTime so real frames cross OnImpactBeat() and emit live CpuParticles3D bursts,
        // then wait until Elapsed >= ImpactTime + 0.14s (frame-rate independent on 120Hz displays).
        float seekTime = Mathf.Max(0.05f, _currentEffect.ImpactTime - 0.08f);
        _currentEffect.SeekTo(seekTime);
        _frameCounter = 0;

        if (_bannerLabel is not null)
        {
            _bannerLabel.Text = $"{_index + 1:D2}. {spell.Name}  [{spell.School} / {spell.Theme}]  ({spell.Id})";
        }
    }

    private void CaptureCurrentSpell()
    {
        if (_index < 0 || _index >= _queue.Count)
        {
            return;
        }

        SpellDefinition spell = _queue[_index];
        Image? img = GetViewport()?.GetTexture()?.GetImage();
        if (img is null)
        {
            return;
        }

        int globalIndex = SpellBook.All.ToList().FindIndex(s => s.Id == spell.Id);
        string fileName = $"{globalIndex + 1:D2}_{spell.Id}.png";
        string fullPath = Path.Combine(_outputDir, fileName);
        img.SavePng(fullPath);
    }

    private void CleanupCurrentEffect()
    {
        if (_currentEffect is not null && GodotObject.IsInstanceValid(_currentEffect))
        {
            _currentEffect.QueueFree();
        }

        _currentEffect = null;
    }

    private TacticsTile? FindClosestTile(Vector3 pos)
    {
        if (_session.Arena is null)
        {
            return null;
        }

        TacticsTile? best = null;
        float bestDistSq = float.MaxValue;
        foreach (TacticsTile tile in _session.Arena.Tiles)
        {
            float d = tile.GlobalPosition.DistanceSquaredTo(pos);
            if (d < bestDistSq)
            {
                bestDistSq = d;
                best = tile;
            }
        }

        return best;
    }

    private void CreateBannerOverlay()
    {
        _overlayLayer = new CanvasLayer { Layer = 100 };
        AddChild(_overlayLayer);

        PanelContainer panel = new()
        {
            Position = new Vector2(18, 16)
        };
        StyleBoxFlat style = new()
        {
            BgColor = new Color(0.05f, 0.06f, 0.10f, 0.78f),
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 8,
            ContentMarginBottom = 8
        };
        panel.AddThemeStyleboxOverride("panel", style);

        _bannerLabel = new Label
        {
            Text = "VFX Showcase Initializing..."
        };
        _bannerLabel.AddThemeFontSizeOverride("font_size", 22);
        _bannerLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.96f, 0.85f));
        panel.AddChild(_bannerLabel);
        _overlayLayer.AddChild(panel);
    }
}
