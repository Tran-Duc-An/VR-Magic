using System;

namespace LHAN.Core
{
    public enum RngStream
    {
        Layout = 1,
        Waves = 2,
        Loot = 3,
        Decor = 4,
        Ui = 5,
        Combat = 6
    }

    public static class Rng
    {
        public static int Derive(int runSeed, int floorIndex, RngStream stream, int salt = 0)
        {
            uint x = Mix(Mix((uint)runSeed) ^ (uint)floorIndex * 0x27D4EB2Fu);
            x = Mix(x ^ (uint)stream * 0x165667B1u ^ (uint)salt);
            return (int)(Mix(x) & 0x7FFFFFFFu);
        }

        public static System.Random For(int runSeed, int floorIndex, RngStream stream, int salt = 0)
            => new System.Random(Derive(runSeed, floorIndex, stream, salt));

        public static uint Mix(uint x)
        {
            x += 0x9E3779B9u;
            x ^= x >> 16;
            x *= 0x85EBCA6Bu;
            x ^= x >> 13;
            x *= 0xC2B2AE35u;
            x ^= x >> 16;
            return x;
        }
    }
}
