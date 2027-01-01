using UnityEngine;

namespace TableTennis
{
    /// <summary>Places what the rules say (cm, a low table, a slightly short one) onto a table of real size, in metres.</summary>
    public static class Court
    {
        public const float Length = 2.74f, Width = 1.525f, Height = 0.76f, NetHeight = 0.1525f;
        public const float BallRadius = 0.024f; // a little over the real 2 cm, to be seen from the far end
        const float Deep = Length / 2 / (float)Flight.TableY;
        const float Above = NetHeight / (float)(Flight.NetTop - Flight.TableZ);
        const float Rest = Height + BallRadius;

        public static Vector3 At(double x, double y, double z)
        {
            float h = z >= Flight.Contact ? Rest + (float)(z - Flight.Contact) * Above
                : Mathf.LerpUnclamped(BallRadius, Rest, (float)((z - 2) / (Flight.Contact - 2)));
            return new Vector3((float)x * Width / 2 / (float)Flight.TableX, h, (float)y * Deep);
        }

        public static Vector3 Floor(double x, double y) => new Vector3((float)x / 100, 0, (float)y * Deep);

        /// <summary>The spin axis in Unity's left-handed space.</summary>
        public static Vector3 Spin(BallState b) => -new Vector3((float)b.wx, (float)b.wz, (float)b.wy);
    }
}
