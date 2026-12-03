namespace Fronglet.Simulation;

public sealed record CreatureTypeDefaults(PersonalityDefaults Personality,float Hunger=30,float Energy=80,float Health=100)
{
    public void Validate(){Personality.Validate();if(!float.IsFinite(Hunger)||Hunger is <0 or >100||!float.IsFinite(Energy)||Energy is <0 or >100||!float.IsFinite(Health)||Health is <1 or >100)throw new InvalidDataException("Invalid creature-type starting values.");}
    public static void ValidateAll(IReadOnlyDictionary<string,CreatureTypeDefaults>? defaults)
    {
        if(defaults==null)return;if(defaults.Count>32)throw new InvalidDataException("Too many creature type defaults.");
        foreach(var (key,value) in defaults){if(string.IsNullOrWhiteSpace(key)||key.Length>48||key.Any(c=>!(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-'))||value==null)throw new InvalidDataException("Invalid creature type key.");value.Validate();}
    }
}
