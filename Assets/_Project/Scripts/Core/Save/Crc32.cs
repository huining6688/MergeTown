using System.Text;

namespace MergeTown.Core.Save
{
    /// <summary>
    /// 标准 CRC32（IEEE 802.3）。只用于"发现文件被改/损坏"，不是加密。
    /// </summary>
    internal static class Crc32
    {
        private static readonly uint[] Table = CreateTable();

        public static string ComputeHex(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            uint crc = 0xFFFFFFFFu;

            for (int i = 0; i < bytes.Length; i++)
            {
                crc = (crc >> 8) ^ Table[(crc ^ bytes[i]) & 0xFF];
            }

            crc ^= 0xFFFFFFFFu;
            return crc.ToString("X8");
        }

        private static uint[] CreateTable()
        {
            var table = new uint[256];
            for (int i = 0; i < 256; i++)
            {
                uint value = (uint)i;
                for (int bit = 0; bit < 8; bit++)
                {
                    value = (value & 1) != 0
                        ? 0xEDB88320u ^ (value >> 1)
                        : value >> 1;
                }
                table[i] = value;
            }
            return table;
        }
    }
}
