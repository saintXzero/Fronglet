using System.Text.Json;
using Fronglet.Simulation;
using Fronglet.Inference;
internal static class CodaReviewChecks
{
    // Review-only aggregate entry point. The ordinary suite still stops on failure.
    public static async Task RunAsync()
    {
        int checks=0;var results=new List<object>();var failures=new List<string>();
        void Check(bool condition,string label){if(!condition)throw new Exception(label);checks++;}
        async Task Run(string name,Func<Task> test)
        {
            int before=checks;
            try{await test();results.Add(new{suite=name,passed=true,checks=checks-before,error=(string?)null});Console.WriteLine("REVIEW_PASS "+name);}
            catch(Exception e){failures.Add(name);results.Add(new{suite=name,passed=false,checks=checks-before,error=e.Message});Console.WriteLine("REVIEW_FAIL "+name+": "+e.Message);}
        }
        Task Sync(Action action){action();return Task.CompletedTask;}
        await Run("DialogueEfficiency",()=>DialogueEfficiencyChecks.RunAsync(Check));
        await Run("ConversationTurnState",()=>ConversationStateChecks.RunAsync(Check));
        await Run("CreationPreview",()=>CreationPreviewChecks.RunAsync(Check));
        await Run("PersonalPlans",()=>PersonalPlanChecks.RunAsync(Check));
        await Run("PromiseOutcomes",()=>Sync(()=>PromiseOutcomeChecks.Run(Check)));
        await Run("EconomyRepairs",()=>Sync(()=>EconomyRepairChecks.Run(Check)));
        await Run("HallProvisioning",()=>HallProvisioningChecks.RunAsync(Check));
        await Run("Gameplay",()=>Sync(()=>GameplayChecks.Run(Check)));
        await Run("P5Settlement",()=>Sync(()=>P5SettlementChecks.Run(Check)));
        await Run("P5AcceptanceReview",()=>Sync(()=>P5AcceptanceReview.Run(Check)));
        await Run("P6NavigationAndSaveScope",()=>Sync(()=>P6NavigationChecks.Run(Check)));
        await Run("Motion",()=>Sync(()=>MotionChecks.Run(Check)));
        await Run("Awareness",()=>Sync(()=>AwarenessChecks.Run(Check)));
        await Run("SocialCognition",()=>SocialCognitionChecks.RunAsync(Check));
        await Run("P2Conversation",()=>P2ConversationChecks.RunAsync(Check));
        await Run("P2ReviewRepair",()=>P2ReviewChecks.RunAsync(Check));
        await Run("ObservationReview",()=>ObservationReviewChecks.RunAsync(Check));
        await Run("PerceptionKnowledge",()=>Sync(()=>PerceptionKnowledgeChecks.Run(Check)));
        await Run("Economy",()=>Sync(()=>EconomyChecks.Run(Check)));
        await Run("Scream",()=>Sync(()=>ScreamChecks.Run(Check)));
        await Run("FriendVisits",()=>Sync(()=>FriendVisitChecks.Run(Check)));
        await Run("GroupConversation",()=>Sync(()=>GroupConversationChecks.Run(Check)));
        await Run("Lifecycle",()=>Sync(()=>LifecycleChecks.Run(Check)));
        await Run("Appraisal",()=>Sync(()=>AppraisalChecks.Run(Check)));
        await Run("Preference",()=>Sync(()=>PreferenceChecks.Run(Check)));
        await Run("Developer",()=>Sync(()=>DeveloperChecks.Run(Check)));
        await Run("LocalProvider",()=>LocalProviderChecks.RunAsync(Check));
        await Run("ModelRuntime",()=>ModelRuntimeChecks.RunAsync(Check));
        await Run("BackendStability",()=>BackendStabilityChecks.RunAsync(Check));
        await Run("SaveLibrary",()=>Sync(()=>SaveLibraryChecks.Run(Check)));
        await Run("BenchmarkProtocol",()=>BenchmarkProtocolChecks.RunAsync(Check));
        await Run("DeferredHearingBeforePresentation",()=>Sync(()=>
        {
            var world=new SimulationWorld(new(){InitialPopulation=2});world.Props.Clear();var a=world.Creatures[0];var b=world.Creatures[1];a.FaceTarget=b.Position;
            var c=world.Capture(a);a.PendingRequest=c.RequestId;Check(world.Apply(new(c,new("speak",a.Position,"Review greeting",b.Id,"Would you like to explore with me?"))),"review fixture greeting failed");
            for(int i=0;i<240&&world.Conversations.Single().Phase!="talk";i++)world.Step(.05f,false);
            var session=world.Conversations.Single();Check(session.PresentationId.HasValue&&!session.PresentationSubmitted,"review fixture must stop before presentation submission");
            Check(b.SocialEpisodes.Count==0,"Listener already received a complete social speech memory before audio was submitted or completed.");
        }));
        await Run("ConversationRepair",()=>Sync(()=>ConversationRepairChecks.Run(Check)));
        await Run("P4StorageAndProtocol",()=>P4Checks.RunAsync(Check));
        await Run("P4AcceptancePolicy",()=>Sync(()=>P4AcceptanceReview.Run(Check)));
        await Run("P4Lifecycle",()=>P4LifecycleChecks.RunAsync(Check));
        Directory.CreateDirectory("work");File.WriteAllText("work/coda-review-results.json",JsonSerializer.Serialize(new{description="Aggregate regression review, including the original Coda suites and integrated changes. Suites stop at their first failure; unreached checks are not passes. No live models or owner save writes.",checks,failedSuites=failures.ToArray(),suites=results},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"CODA_REVIEW checks_passed={checks} suites_failed={failures.Count}");if(failures.Count>0)Environment.ExitCode=1;
    }
}
