namespace FG.Sim
{
    /// <summary>
    /// Hằng số nền tảng của simulation.
    /// Nằm trong FG.Sim nên TUYỆT ĐỐI không dùng UnityEngine.
    /// </summary>
    public static class SimInfo
    {
        public const string AssemblyName = "FG.Sim";

        /// <summary>Số tick mô phỏng mỗi giây: "đồng hồ" duy nhất của game logic.</summary>
        public const int TicksPerSecond = 60;
    }
}