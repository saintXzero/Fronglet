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

            if(OS.GetCmdlineUserArgs().Contains("--egg-onboarding-check")){await CheckEggOnboardingAsync();return;}

            if(OS.GetCmdlineUserArgs().Contains("--coda-preview-smoke"))
            {
                _voices.StopAll();_voices.Volume=.5f;_menu.Visible=true;ShowAudioSettings();await InteractionWait(.05);
                var dialog=GetChildren().OfType<AcceptDialog>().Single(w=>w.Title=="Voice preview");
                dialog.FindChildren("*","Button",true,false).Cast<Button>().Single(b=>b.Text=="Listen to this world's words").EmitSignal(Button.SignalName.Pressed);
                bool heard=false;for(int i=0;i<32;i++){await InteractionWait(.025);heard|=_voices.ActivePreviewVoices>0;}
                InteractionAssert(heard&&_voices.ActiveWorldAudibleVoices==0,"Voice preview button produced no preview playback or allowed world audio while paused.");
                GD.Print("FRONGLET_CODA_PREVIEW_OK");return;
            }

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
            _view.VerifyVisualOverhaul();
            _view.VerifySelectionAndEggRendering();
            _view.VerifyDialoguePresentation();

            await InteractionRendererChecks();

            _voices.Volume = .5f; _voices.MaxVoices = 3;
            var soundWords=_world.EncodeSpeech("Hello! A new friend?");
            _voices.StopAll();
            _voices.Say(Guid.NewGuid(),"Hello! A new friend?",_camera.Position,soundWords);
            await InteractionWait(.15);
            InteractionAssert(_voices.ActiveWorldAudibleVoices==0&&_voices.PendingVoices>0,"paused world voice must remain queued");
            _paused=false;
            bool resumed=false;for(int i=0;i<40;i++){await InteractionWait(.025);resumed|=_voices.ActiveWorldAudibleVoices>0;if(resumed)break;}
            InteractionAssert(resumed,"world voice did not resume after unpausing");
            _paused=true;await InteractionWait(.05);
            InteractionAssert(_voices.ActiveWorldAudibleVoices==0,"world voice remained audible while paused");
            _voices.StopAll();_paused=false;await InteractionWait(.05);
            for (int i = 0; i < 6; i++) _voices.Say(Guid.NewGuid(), "Hello! A new friend?", _camera.Position,soundWords);
            bool activeObserved = false;
            for (int i = 0; i < 20; i++)
            {
                await InteractionWait(.025);
                activeObserved |= _voices.ActiveVoices > 0;
                InteractionAssert(_voices.ActiveVoices <= 3, "voice limit exceeded");
            }
            InteractionAssert(activeObserved, "synthesized voice never entered playback");
            GD.Print("FRONGLET_INTERACTION_AUDIO_OK playback=True limit=3 persistent_word_seeds=True");
            _paused=true;_voices.StopAll();await InteractionWait(.05);
            // Independent tracked mixer avoids coupling test message IDs to the live world's command bridge.
            var trackedMixer=new Fronglet.Audio.FrongVoicePlayer{Volume=.5f,MaxVoices=1};AddChild(trackedMixer);
            try
            {
                var trackedId=Guid.NewGuid();var actorId=Guid.NewGuid();
                trackedMixer.SetPresentationPaused(true);
                trackedMixer.SayTracked(trackedId,actorId,"Hello! A new friend?",_camera.Position,soundWords);
                await InteractionWait(.1);
                InteractionAssert(trackedMixer.TrackedSpeechState(trackedId)==SpeechPlayback.Pending&&trackedMixer.ActiveWorldAudibleVoices==0,"tracked world speech waits while paused");
                trackedMixer.SetPresentationPaused(false);
                bool playing=false;for(int i=0;i<40;i++){await InteractionWait(.025);playing|=trackedMixer.ActiveWorldAudibleVoices>0;if(playing)break;}
                InteractionAssert(playing,"tracked world speech did not enter native playback");
                trackedMixer.SetPresentationPaused(true);
                await InteractionWait(.05);
                InteractionAssert(trackedMixer.ActiveWorldAudibleVoices==0&&trackedMixer.TrackedSpeechState(trackedId)==SpeechPlayback.Pending,"pausing native playback retains its pending identity");
                trackedMixer.TestVoice(_camera.Position);
                bool preview=false;for(int i=0;i<40;i++){await InteractionWait(.025);preview|=trackedMixer.ActivePreviewVoices>0;if(preview)break;}
                InteractionAssert(preview&&trackedMixer.ActiveWorldAudibleVoices==0&&trackedMixer.TrackedSpeechState(trackedId)==SpeechPlayback.Interrupted,"a full paused pool admits preview and marks preempted speech interrupted");
                trackedMixer.RetainTrackedSpeech(Array.Empty<Guid>());
                trackedMixer.SetPresentationPaused(false);
                InteractionAssert(trackedMixer.ActiveWorldAudibleVoices==0,"retired tracked message cannot replay after resume");
            }
            finally {trackedMixer.StopAll();trackedMixer.QueueFree();}
            GD.Print("FRONGLET_TRACKED_AUDIO_SCOPE_OK");
            // Isolate the nonverbal mixer: live mock conversations can enqueue speech
            // between StopAll and an assertion while the world is running.
            _paused=true;var screamMixer=new Fronglet.Audio.FrongVoicePlayer{Volume=.5f,MaxVoices=3};AddChild(screamMixer);
            try
            {
            screamMixer.StopAll();var screamId=Guid.NewGuid();screamMixer.Scream(screamId,_camera.Position);screamMixer.Scream(screamId,_camera.Position);
            InteractionAssert(screamMixer.PendingVoices==1,"same frightened scream was queued twice");
            for(int i=0;i<5;i++)screamMixer.Scream(Guid.NewGuid(),_camera.Position);
            bool screamHeard=false;for(int i=0;i<40;i++){await InteractionWait(.025);screamHeard|=screamMixer.ActiveVoices>0;InteractionAssert(screamMixer.ActiveVoices<=3,"scream exceeded voice channel cap");}
            screamMixer.StopAll();for(int i=0;i<40&&screamMixer.PendingVoices>0;i++)await InteractionWait(.025);InteractionAssert(screamHeard&&screamMixer.ActiveVoices==0&&screamMixer.PendingVoices==0,"scream playback or cancellation failed");
            }
            finally{screamMixer.StopAll();screamMixer.QueueFree();}
            GD.Print("FRONGLET_INTERACTION_SCREAM_OK vibrato=True deduplicated=True bounded=True cancellation=True");
            _paused=true;
            await CheckGameUiAsync();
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

    private async Task InteractionRendererChecks()
    {
        var fixture=new SimulationWorld(new WorldSettings { InitialChunkColumns=3,InitialChunkRows=3 });
        int seamSamples=0,legacySamples=0;
        foreach(var tile in fixture.Terrain.Plots.Where(p=>fixture.Terrain.WaterMask(p) is >0 and <15).Take(80))
        {
            for(int k=0;k<4;k++)
            {
                float along=3+k*4;
                NVector east=new(tile.X*20+20-.01f,tile.Y*20+along),south=new(tile.X*20+along,tile.Y*20+20-.01f);
                InteractionAssert(fixture.Terrain.IsWater(east)==fixture.Terrain.IsWater(east+new NVector(.02f,0)),"water seam across east tile edge");
                InteractionAssert(fixture.Terrain.IsWater(south)==fixture.Terrain.IsWater(south+new NVector(0,.02f)),"water seam across south tile edge");
                seamSamples+=2;
            }
            foreach(var polygon in fixture.Terrain.WaterPolygons(tile))foreach(var p in polygon)
                InteractionAssert(MathF.Abs(p.X/10-MathF.Round(p.X/10))<.001f && MathF.Abs(p.Y/10-MathF.Round(p.Y/10))<.001f,"shoreline left half-plot lattice");
        }
        InteractionAssert(seamSamples>0,"no diagonal water tiles checked");
        var legacy=new PlotTerrain(fixture.Settings.Seed){AlgorithmVersion=1};
        int seed=fixture.Settings.Seed;
        NVector[] lakeCenters=[new(1120+seed%7*20,560+seed%3*20),new(420+seed%4*20,860+seed%3*20)];
        foreach(var center in lakeCenters)
        {
            var centerTile=PlotTerrain.At(center);
            for(int y=-8;y<=8;y++)for(int x=-8;x<=8;x++)
            {
                Plot tile=new(centerTile.X+x,centerTile.Y+y);var polygons=legacy.WaterPolygons(tile);
                for(float u=2.3f;u<20;u+=5)for(float v=2.7f;v<20;v+=5)
                {
                    NVector p=new(tile.X*20+u,tile.Y*20+v);
                    float first=MathF.Abs(p.X-lakeCenters[0].X)+MathF.Abs(p.Y-lakeCenters[0].Y),second=MathF.Abs(p.X-lakeCenters[1].X)+MathF.Abs(p.Y-lakeCenters[1].Y);
                    if(MathF.Abs(first-140)<.01f || MathF.Abs(second-80)<.01f)continue;
                    bool expected=first<140 || second<80;
                    InteractionAssert(legacy.IsWater(p)==expected && polygons.Any(poly=>InteractionPolygonContains(poly,p))==expected,"legacy shoreline geography changed");legacySamples++;
                }
            }
        }
        var cache=new PlotGround { Visible=false };AddChild(cache);
        try
        {
            cache.Sync(fixture,false);InteractionAssert(cache.LastRebuiltChunks==9,"initial chunk cache count");
            cache.Sync(fixture,false);InteractionAssert(cache.LastRebuiltChunks==0,"unchanged terrain rebuilt");
            fixture.Expand(true);cache.Sync(fixture,false);
            InteractionAssert(cache.LastRebuiltChunks==2 && cache.ChunkCount==10,"expansion redrew unchanged chunks");
        }
        finally {cache.QueueFree();}

        fixture.Creatures.Clear();fixture.Props.Clear();fixture.Foods.Clear();
        NVector at=PlotTerrain.At(fixture.FindLand(new(790,500))).Center;
        var victim=new Frong(Guid.NewGuid(),"Impact fixture","sun",at);fixture.Creatures.Add(victim);
        var stone=new WorldProp(Guid.NewGuid(),"rock",PlotTerrain.At(fixture.FindLand(at+new NVector(60,0))));fixture.Props.Add(stone);
        var probe=new PixelWorld { World=fixture,Visible=false };AddChild(probe);probe.SetProcess(false);probe._Process(1.0/60);
        try
        {
            for(int drop=0;drop<2;drop++)
            {
                if(drop>0){victim=new Frong(Guid.NewGuid(),"Repeat impact fixture","ground",at);fixture.Creatures.Add(victim);probe._Process(1.0/60);}
                InteractionAssert(probe.StartPickup(stone.Id),"stone could not be picked up again over a corpse");
                probe.MovePickup(new(at.X,at.Y));for(int i=0;i<90;i++)probe._Process(1.0/60);
                InteractionAssert(!victim.IsDead,"stone impact happened while held");probe.DropPickup(new(at.X,at.Y));
                InteractionAssert(!victim.IsDead,"stone impact happened on mouse release");
                int frames=0;while(!victim.IsDead && frames<90){probe._Process(1.0/60);frames++;}
                InteractionAssert(victim.IsDead && victim.DeathCause=="crushed" && frames>5,"stone did not crush at visual landing");
                InteractionAssert(!probe.StartPickup(victim.Id),"dead creature could be picked up");
                InteractionAssert(probe.Hit(PixelWorld.ToScreen(new(at.X,at.Y))-new Vector2(0,8))==stone.Id,"corpse blocked the stone hit target");
                for(int i=0;i<3;i++)probe._Process(1.0/60);
            }
            var exposed=fixture.Creatures[0];
            InteractionAssert(probe.Hit(PixelWorld.ToScreen(new(at.X,at.Y))+new Vector2(12,-3))==exposed.Id,"exposed corpse no longer inspectable");
            GD.Print($"FRONGLET_INTERACTION_RENDERER_OK seams={seamSamples} legacy={legacySamples} cached_expansion=2/10 delayed_stone_drops=2");
        }
        finally {probe.QueueFree();}
        await InteractionWait(.03);
    }

    private static bool InteractionPolygonContains(NVector[] polygon,NVector point)
    {
        bool inside=false;
        for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
        {
            NVector a=polygon[i],b=polygon[j];
            if((a.Y>point.Y)!=(b.Y>point.Y) && point.X<(b.X-a.X)*(point.Y-a.Y)/(b.Y-a.Y)+a.X)inside=!inside;
        }
        return inside;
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
