using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

namespace OrbitInstaller
{
    // Read-only structural preflight for supported Windows game installations.
    // Store binaries need not have identical hashes; BepInEx builds their own proxies.
    public static class EpicPreflight
    {
        public static string Check(string root, string version, string unity, int metadataVersion, string[] required)
        {
            if (String.IsNullOrEmpty(version) || String.IsNullOrEmpty(unity) || required == null || required.Length == 0)
                return "Package compatibility information is missing";
            string data = Path.Combine(root, "Among Us_Data");
            string identity = Path.Combine(data, "app.info");
            if (!File.Exists(identity)) return "Among Us game identity file is missing; check your game installation";
            string[] lines = File.ReadAllLines(identity);
            if (lines.Length < 2 || lines[0].Trim('\uFEFF', ' ', '\r') != "Innersloth" || lines[1].Trim() != "Among Us")
                return "The selected folder does not identify itself as Among Us";
            ushort gameMachine = 0;
            foreach (string name in new[] { "Among Us.exe", "GameAssembly.dll", "UnityPlayer.dll" })
            {
                string path = Path.Combine(root, name);
                if (!File.Exists(path)) return name + " is missing; check your game installation";
                using (BinaryReader reader = new BinaryReader(File.OpenRead(path)))
                {
                    if (reader.BaseStream.Length < 64 || reader.ReadUInt16() != 0x5A4D) return name + " is not a Windows executable";
                    reader.BaseStream.Position = 0x3C;
                    uint pe = reader.ReadUInt32();
                    if (pe < 64 || (long)pe + 6 > reader.BaseStream.Length) return name + " has an invalid Windows header";
                    reader.BaseStream.Position = pe;
                    if (reader.ReadUInt32() != 0x4550) return name + " is not a Windows executable";
                    ushort machine = reader.ReadUInt16();
                    if (machine != 0x014C && machine != 0x8664) return name + " uses an unsupported Windows architecture";
                    if (gameMachine != 0 && machine != gameMachine) return name + " uses a different Windows architecture than Among Us.exe";
                    gameMachine = machine;
                }
            }
            string globalsPath = Path.Combine(data, "globalgamemanagers");
            if (!File.Exists(globalsPath)) return "Unity game settings are missing; check your game installation";
            byte[] globals = File.ReadAllBytes(globalsPath);
            // Unity writes its engine version in the serialized file header.
            string header = Encoding.ASCII.GetString(globals, 0, Math.Min(256, globals.Length));
            if (!header.Contains(unity + "\0")) return "Unsupported Unity engine; this installer expects " + unity;
            // PlayerSettings bundleVersion is a length-prefixed serialized string.
            if (!ContainsSerializedString(globals, version)) return "Different game release; this installer expects " + version + ". Latest in the store can differ from the supported release";
            string metaPath = Path.Combine(data, "il2cpp_data", "Metadata", "global-metadata.dat");
            if (!File.Exists(metaPath)) return "IL2CPP metadata is missing; check your game installation";
            byte[] meta = File.ReadAllBytes(metaPath);
            if (meta.Length < 32 || BitConverter.ToUInt32(meta, 0) != 0xFAB11BAF || BitConverter.ToInt32(meta, 4) != metadataVersion)
                return "Unsupported or damaged IL2CPP metadata; expected format " + metadataVersion;
            uint start = BitConverter.ToUInt32(meta, 24), count = BitConverter.ToUInt32(meta, 28);
            if (start < 32 || count == 0 || (long)start + count > meta.Length) return "Invalid IL2CPP symbol table";
            HashSet<string> symbols = new HashSet<string>(StringComparer.Ordinal);
            int end = (int)(start + count), pos = (int)start;
            while (pos < end)
            {
                int next = Array.IndexOf(meta, (byte)0, pos, end - pos);
                if (next < 0) return "Unterminated IL2CPP symbol table";
                symbols.Add(Encoding.UTF8.GetString(meta, pos, next - pos));
                pos = next + 1;
            }
            foreach (string symbol in required)
                if (!symbols.Contains(symbol)) return "Required game API symbol is missing: " + symbol;
            return null;
        }

        private static bool ContainsSerializedString(byte[] data, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            for (int i = 4; i + bytes.Length <= data.Length; i++)
            {
                if (data[i] != bytes[0] || BitConverter.ToInt32(data, i - 4) != bytes.Length) continue;
                int n = 0;
                while (n < bytes.Length && data[i + n] == bytes[n]) n++;
                if (n == bytes.Length) return true;
            }
            return false;
        }
    }
}
