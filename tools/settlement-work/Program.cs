try
{
    if(args is ["self-test"] or ["integrated"])
    {
        int n=0;
        KitchenShiftChecks.Run(args[0]=="integrated",(ok,label)=>{if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);n++;});
        Console.WriteLine($"FRONGLET_KITCHEN_SHIFT_OK checks={n} integration={args[0]=="integrated"} synthetic=True");return 0;
    }
    if(args is ["mock-paired"]){await KitchenWorkTrial.Mock();return 0;}
    if(args is ["live-paired",var setup,var spec]){await KitchenWorkTrial.Run(setup,spec);return 0;}
    Console.Error.WriteLine("Choose self-test, integrated, mock-paired, or live-paired <trusted local setup export> <explicit direct spec>.");return 2;
}
catch(Exception e){Console.Error.WriteLine("FAIL "+e.GetType().Name+": "+e.Message);return 1;}
