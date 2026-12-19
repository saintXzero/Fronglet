// No external models, network listeners, credentials, or world folders.
int count=0;
await V004ProviderChecks.RunAsync((ok,label)=>{if(!ok)throw new InvalidOperationException("FAIL "+label);Console.WriteLine("PASS "+label);count++;});
Console.WriteLine("V004 A2 provider/scheduler checks passed: "+count);
