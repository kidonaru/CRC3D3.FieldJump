namespace CRC3D3.FieldJump
{
    internal enum RaceDifficulty { Easy, Normal, Hard }

    internal static class RaceDifficulties
    {
        internal static readonly (string Label, int Kmh)[] Levels = { ("簡単", 144), ("普通", 200), ("難しい", 244) };

        internal static (string Label, int Kmh) Level(this RaceDifficulty difficulty) => Levels[(int)difficulty];
    }
}
