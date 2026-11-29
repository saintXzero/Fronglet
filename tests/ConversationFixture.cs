using Fronglet.Simulation;

internal static class ConversationFixture
{
    public static void UntilReady(SimulationWorld world,ConversationState session,int maxTicks=500)
    {
        for(int i=0;i<maxTicks&&world.Conversations.Contains(session)&&!world.ConversationReadySpeaker(session.NextSpeakerId);i++)world.Step(.05f);
        if(!world.Conversations.Contains(session)||!world.ConversationReadySpeaker(session.NextSpeakerId))
            throw new InvalidOperationException("Conversation did not become ready in bounded presentation time: "+session.TurnStage);
    }
}
