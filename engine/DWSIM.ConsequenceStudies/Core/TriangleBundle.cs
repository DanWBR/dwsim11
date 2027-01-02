namespace DWSIM.ConsequenceStudies.Core
{
    /// <summary>
    /// A flat set of triangles in world coordinates (m), as the obstacle masks of the dispersion engines read
    /// them: each array holds 3 * <see cref="TriangleCount"/> values (x, y, z of that corner of every triangle).
    /// </summary>
    public sealed class TriangleBundle
    {
        public float[] P0;
        public float[] P1;
        public float[] P2;
        public int TriangleCount;
    }
}
