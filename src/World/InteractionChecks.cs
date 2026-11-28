using System.Security.Cryptography;
using Fronglet.Simulation;
using Godot;
using NVector = System.Numerics.Vector2;

namespace Fronglet.World;

public partial class FrongletApp
{
    /// <summary>Opt-in engine-level integration checks; normal play never calls this.</summary>
    public async void StartInteractionChecks()
    {
        int exitCode = 0;
        try
        {
            ulong deadline = Time.GetTicksMsec() + 10000;
            while (!_modelReady && Time.GetTicksMsec() < deadline) await InteractionWait(.03);
            InteractionAssert(_modelReady, "cognition fixture did not become ready");
            StartWorld(); _paused = true; _food = false; _view.FoodTool = false;
            _world.CancelCognition();
            await InteractionWait(.15);

            var frong = _world.Creatures.First();
            NVector initialFrong = frong.Position;
            await InteractionDrag(frong.Id, initialFrong, () => frong.Held, "Frong");
            InteractionAssert(!frong.Held && _world.CanWalk(frong.Position) && NVector.Distance(frong.Position, initialFrong) > 10,
                $"Frong drop failed: held={frong.Held} from={initialFrong} to={frong.Position}");
            GD.Print($"FRONGLET_INTERACTION_FRONG_OK from={initialFrong} to={frong.Position}");

            var rock = _world.Props.Where(p => p.Kind == "rock")
                .OrderBy(p => NVector.DistanceSquared(p.Position, frong.Position))
                .FirstOrDefault(p => _view.Hit(PixelWorld.ToScreen(new(p.Position.X, p.Position.Y)) - new Vector2(0, 9)) == p.Id
                    && _world.CanWalk(InteractionDropGround(p.Position, new(80, 50))));
            InteractionAssert(rock != null, "no unobscured rock with a valid neighboring drop point");
            NVector initialRock = rock!.Position;
            await InteractionDrag(rock.Id, initialRock, () => rock.Held, "stone");
            InteractionAssert(!rock.Held && _world.CanWalk(rock.Position) && NVector.Distance(rock.Position, initialRock) > 10,
                $"stone drop failed: held={rock.Held} from={initialRock} to={rock.Position}");
            InteractionAssert(rock.Position == PlotTerrain.At(rock.Position).Center, "stone did not snap to a square plot");
            GD.Print($"FRONGLET_INTERACTION_STONE_OK from={initialRock} to={rock.Position}");

            // All three events can arrive within one rendered frame during a fast
            // drag. Their own positions must drive the gesture, not a final cursor poll.
            NVector beforeFastDrag = frong.Position;
            _camera.Position = PixelWorld.ToScreen(new(frong.Position.X, frong.Position.Y)) + new Vector2(75, 0);
            _camera.ResetSmoothing();
            await InteractionWait(.4);
            Vector2 fastStart = GetViewport().GetCanvasTransform() * (PixelWorld.ToScreen(new(frong.Position.X, frong.Position.Y)) - new Vector2(0, 9));
            Vector2 fastEnd = fastStart + new Vector2(80, 50);
            InteractionPointer(fastStart, null);
            InteractionPointer(fastStart, true);
            InteractionPointer(fastEnd, null, fastEnd - fastStart, MouseButtonMask.Left);
            InteractionPointer(fastEnd, false);
            await InteractionWait(.7);
            InteractionAssert(!frong.Held && !_picking && _world.CanWalk(frong.Position) && NVector.Distance(frong.Position, beforeFastDrag) > 10,
                $"same-frame fast drag failed: from={beforeFastDrag} to={frong.Position}, held={frong.Held}, picking={_picking}");
            GD.Print("FRONGLET_INTERACTION_FAST_DRAG_OK");

            var directions = PixelArt.Create();
            try
            {
                foreach (string species in new[] { "ground", "sun" })
                {
                    var hashes = new HashSet<string>();
                    for (int direction = 0; direction < 8; direction++)
                    {
                        using var bitmap = directions[$"{species}:{direction}:0"].GetImage();
                        hashes.Add(Convert.ToHexString(SHA256.HashData(bitmap.GetData())));
                    }
                    InteractionAssert(hashes.Count == 8, $"{species} has {hashes.Count} distinct directions instead of 8");
                }
            }
            finally { foreach (var texture in directions.Values) texture.Dispose(); }
            GD.Print("FRONGLET_INTERACTION_DIRECTIONS_OK ground=8 sun=8");

            _voices.Volume = .5f; _voices.MaxVoices = 3;
            for (int i = 0; i < 6; i++) _voices.Say(Guid.NewGuid(), "Hello! A new friend?", _camera.Position);
            bool activeObserved = false;
            for (int i = 0; i < 20; i++)
            {
                await InteractionWait(.025);
                activeObserved |= _voices.ActiveVoices > 0;
                InteractionAssert(_voices.ActiveVoices <= 3, "voice limit exceeded");
            }
            InteractionAssert(activeObserved, "synthesized voice never entered playback");
            GD.Print("FRONGLET_INTERACTION_AUDIO_OK playback=True limit=3");
            GD.Print("FRONGLET_INTERACTION_CHECKS_OK");
        }
        catch (Exception error)
        {
            exitCode = 1;
            GD.Print("FRONGLET_INTERACTION_CHECKS_FAILED " + error.Message);
            GD.PushError(error.ToString());
        }
        finally
        {
            InteractionPointer(GetViewport().GetMousePosition(), false);
            _voices.StopAll();
            await InteractionWait(.3); // Let AudioServer retire stopped WAV playback resources.
            GetTree().Quit(exitCode);
        }
    }

    private async Task InteractionDrag(Guid id, NVector ground, Func<bool> isHeld, string label)
    {
        _camera.Position = PixelWorld.ToScreen(new(ground.X, ground.Y)) + new Vector2(75, 0);
        _camera.ResetSmoothing();
        await InteractionWait(.55);
        Vector2 worldBody = PixelWorld.ToScreen(new(ground.X, ground.Y)) - new Vector2(0, 9);
        Vector2 start = GetViewport().GetCanvasTransform() * worldBody;
        InteractionAssert(start.X is > 80 and < 1050 && start.Y is > 180 and < 760, $"{label} target outside interactive viewport: {start}");
        InteractionPointer(start, null);
        await InteractionWait(.03);
        InteractionPointer(start, true);
        await InteractionWait(.27);
        InteractionAssert(_pressCandidate == id && _picking && isHeld(),
            $"{label} press/hold not recognized: expected={id}, candidate={_pressCandidate}, nativeLeft={Input.IsMouseButtonPressed(MouseButton.Left)}, picking={_picking}, held={isHeld()}, viewportMouse={GetViewport().GetMousePosition()}, injected={start}");
        GD.Print($"FRONGLET_INTERACTION_HOLD_OK entity={label} nativeLeft={Input.IsMouseButtonPressed(MouseButton.Left)}");
        Vector2 end = start + new Vector2(80, 50);
        InteractionPointer(end, null, end - start, MouseButtonMask.Left);
        await InteractionWait(.3);
        InteractionAssert(isHeld(), $"{label} was released during drag");
        InteractionPointer(end, false);
        await InteractionWait(.7);
        InteractionAssert(!isHeld() && !_picking && _pressCandidate == null, $"{label} release did not clear pickup state");
    }

    private NVector InteractionDropGround(NVector ground, Vector2 viewportDelta)
    {
        Vector2 projected = PixelWorld.ToScreen(new(ground.X, ground.Y));
        Vector2 target = PixelWorld.ToGround(projected + viewportDelta / _camera.Zoom);
        return new(target.X, target.Y);
    }

    private void InteractionPointer(Vector2 position, bool? pressed, Vector2 relative = default, MouseButtonMask buttons = 0)
    {
        // ParseInputEvent takes native window coordinates. In headless mode the
        // dummy window can be 64px while this game's logical viewport is 1440px.
        var embedder = GetViewport().GetFinalTransform();
        Vector2 nativePosition = embedder * position;
        Vector2 nativeRelative = embedder * (position + relative) - nativePosition;
        if (pressed.HasValue)
        {
            using var pointer = new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Left, Pressed = pressed.Value,
                ButtonMask = pressed.Value ? MouseButtonMask.Left : 0,
                Position = nativePosition, GlobalPosition = nativePosition
            };
            Input.ParseInputEvent(pointer);
        }
        else
        {
            using var pointer = new InputEventMouseMotion
            {
                Position = nativePosition, GlobalPosition = nativePosition, Relative = nativeRelative,
                ButtonMask = buttons
            };
            Input.ParseInputEvent(pointer);
        }
        Input.FlushBufferedEvents();
    }

    private async Task InteractionWait(double seconds)
        => await ToSignal(GetTree().CreateTimer(seconds, true, false, true), SceneTreeTimer.SignalName.Timeout);

    private static void InteractionAssert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
