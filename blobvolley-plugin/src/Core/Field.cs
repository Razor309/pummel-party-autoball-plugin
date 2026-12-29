namespace BlobVolley.Core
{
    /// <summary>The net stands at x = 0, the ground is y = 0. Team 0 plays on the left, team 1 on the right.</summary>
    public sealed class Field
    {
        public const float NetRadius = 0.14f;

        public readonly float Left, Right;

        public Field(Params p, int leftPlayers, int rightPlayers)
        {
            Left = -p.Half(leftPlayers, rightPlayers);
            Right = p.Half(rightPlayers, leftPlayers);
        }

        public float Middle(int team) => (team == 0 ? Left : Right) / 2f;
        public static int SideOf(float x) => x > 0 ? 1 : 0;
    }
}
