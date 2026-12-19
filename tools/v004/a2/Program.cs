if(args.Length>1||args.Length==1&&args[0]!="--direct-loopback"){Console.Error.WriteLine("A2Checks [--direct-loopback]");return 2;}
int count=0;
void Check(bool ok,string label){if(!ok)throw new InvalidOperationException("FAIL "+label);Console.WriteLine("PASS "+label);count++;}
if(args.Length==1)await V004DirectPeerChecks.RunAsync(Check); // synthetic loopback only; no model weights
else await V004ProviderChecks.RunAsync(Check);               // in-process controlled transport only
Console.WriteLine("V004 A2 provider/scheduler checks passed: "+count);return 0;
