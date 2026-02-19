using ACE.Shared.Mods;

namespace CustomAetheria;
public class Mod : BasicMod
{
    public Mod() : base() => Setup(nameof(CustomAetheria), new PatchClass(this));
}