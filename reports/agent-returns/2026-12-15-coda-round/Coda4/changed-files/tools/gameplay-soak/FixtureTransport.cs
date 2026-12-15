using System.Net;
using System.Text.Json;
using Fronglet.Inference;

namespace Fronglet.GameplaySoak;

// In-process HTTP handler: no socket, owner endpoint, weights or real model. The real
// LocalInferenceProvider still builds, validates, parses, retries and schedules requests.
internal sealed class FixtureTransport : HttpMessageHandler
{
    private int _turn;
    private static readonly string[] Lines=["What do you like about this clearing?","I enjoy the shade near trees.","Would you rather explore or rest?","I prefer wandering in the morning.","What makes you feel comfortable?","Quiet places are pleasant to me.","Do you enjoy meeting new companions?","I am curious about unfamiliar paths."];
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
    {
        if(request.Method==HttpMethod.Get)return Reply(new{data=new[]{new{id="fixture-ground"},new{id="fixture-sun"}}});
        await Task.Delay(25,token);
        using var doc=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));var root=doc.RootElement;
        var schema=root.GetProperty("response_format").GetProperty("json_schema");var props=schema.GetProperty("schema").GetProperty("properties");
        string Pick(string field,params string[] preferred){var values=props.GetProperty(field).GetProperty("enum").EnumerateArray().Select(e=>e.GetString()!).ToArray();return preferred.FirstOrDefault(values.Contains)??values[0];}
        int turn=Interlocked.Increment(ref _turn);
        object visible=schema.GetProperty("name").GetString() switch
        {
            "frong_action"=>new{action=turn%5==0?Pick("action","explore"):turn%3==0?Pick("action","join","eat","explore"):Pick("action","speak","eat","explore")},
            "frong_speech"=>new{speech=Lines[turn%Lines.Length],leave=false,to=Pick("to","all")},
            "social_focus"=>new{goal=Pick("goal","answer"),memory=Pick("memory","none")},
            "self_review"=>new{goal=Pick("goal","remember","explore","wait"),summary="I want to learn about my surroundings."},
            _=>throw new InvalidDataException("Unexpected fixture schema.")
        };
        return Reply(new{model=root.GetProperty("model").GetString(),choices=new[]{new{finish_reason="stop",message=new{content=JsonSerializer.Serialize(visible)}}},usage=new{prompt_tokens=100,completion_tokens=20,completion_tokens_details=new{reasoning_tokens=0}}});
    }
    private static HttpResponseMessage Reply(object data)=>new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(data))};
}
