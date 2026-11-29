using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;
internal static class ConversationLiveRun
{
    public static async Task RunAsync(string id)
    {
        if(!Guid.TryParseExact(id,"N",out _))throw new ArgumentException("A world ID is required.");
        var saved=SqliteWorldStore.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Godot","app_userdata","Fronglet","worlds",id,"world.sqlite"));
        var profiles=saved.ModelProfiles!.Select(p=>p with{EnableThinking=false}).ToArray();
        using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(4));var rows=new List<object>();
        try
        {
            await LocalModelSetup.EnsureLoadedAsync(profiles,deadline.Token);var provider=new LocalInferenceProvider(profiles);await provider.ValidateAsync(deadline.Token);
            var world=new SimulationWorld(saved.Settings with{InitialPopulation=2,StartWithEgg=false});world.Props.Clear();world.Foods.Clear();
            var first=world.Creatures[0];var second=world.Creatures[1];first.Position=first.PreviousPosition=new(760,490);second.Position=second.PreviousPosition=new(796,490);first.FaceTarget=second.Position;
            foreach(var f in world.Creatures){f.Hunger=0;f.Energy=90;f.NextDecision=1000;}
            var opening=world.Capture(first);first.PendingRequest=opening.RequestId;world.Apply(new(opening,new("speak",first.Position,"Live fixture opening",second.Id,"What would you like to learn about me?")));
            for(int i=0;i<240&&world.Conversations.Single().Phase=="approach";i++)world.Step(.05f);
            for(int turn=0;turn<4&&world.Conversations.Count>0;turn++)
            {
                var group=world.Conversations.Single();while(world.Time<group.NextTurnAt)world.Step(.05f);
                var actor=world.Creatures.First(f=>f.Id==group.NextSpeakerId);var context=world.Capture(actor);actor.PendingRequest=context.RequestId;
                var timer=Stopwatch.StartNew();var task=provider.DecideAsync(context,deadline.Token);double last=0;
                while(!task.IsCompleted){await Task.Delay(50,deadline.Token);double now=timer.Elapsed.TotalSeconds;world.Step((float)Math.Min(.5,now-last));last=now;}
                var decision=await task;bool accepted=world.Apply(new(context,decision));
                var row=new{turn=turn+1,actor.Name,actor.ModelProfile,seconds=timer.Elapsed.TotalSeconds,accepted,decision.Action,decision.Message,distance=Vector2.Distance(first.Position,second.Position),context.ConversationMessage};rows.Add(row);Console.WriteLine(JsonSerializer.Serialize(row));
                if(!accepted)throw new InvalidOperationException("Live conversation reply was rejected.");
            }
            Directory.CreateDirectory("reports/measurements");string file="reports/measurements/2026-11-29-conversation-perception.json";
            await File.WriteAllTextAsync(file,JsonSerializer.Serialize(new{description="Isolated two-creature conversation using the owner's exact 4B/9B assignments and editable guidance; Thinking off only in this probe. Fixed fixture opening followed by up to four real model turns. No owner save/profile writes. No baseline speed or sustained population claim.",provider.Completed,provider.Failed,provider.HttpRequests,rows},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("CONVERSATION_LIVE_RECORDED "+file);
        }
        finally{using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(35));await LocalModelSetup.ReleaseOwnedAsync(cleanup.Token);}
    }
}
