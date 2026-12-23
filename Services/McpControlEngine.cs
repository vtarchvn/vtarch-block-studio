using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace VTARCH.BlockStudio.Services
{
    public static class McpControlEngine
    {
        public sealed class McpStatusInfo
        {
            public bool Enabled { get; set; }
            public bool ReadOnly { get; set; }
            public bool BridgeInstalled { get; set; }
            public bool ServerFound { get; set; }
            public string DataDir { get; set; }
            public string ServerExePath { get; set; }
        }

        public static string ResolveDataDir()
        {
            string over = Environment.GetEnvironmentVariable("RTK_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(over)) return over;

            // Check portable.txt inside RTK.McpBridge.bundle (matches RTK MCP OneClick portable mode!)
            try
            {
                string rtkBundle = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Autodesk", "ApplicationPlugins", "RTK.McpBridge.bundle");
                string marker = Path.Combine(rtkBundle, "portable.txt");
                if (File.Exists(marker))
                {
                    string custom = File.ReadAllText(marker, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(custom))
                        return Path.IsPathRooted(custom) ? custom : Path.GetFullPath(Path.Combine(rtkBundle, custom));
                    return Path.Combine(rtkBundle, "data");
                }
            }
            catch { }

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RTK MCP OneClick");
        }

        public static string ResolveServerExePath()
        {
            string dllDir = Path.GetDirectoryName(typeof(McpControlEngine).Assembly.Location) ?? "";
            string[] candidates = new[]
            {
                Path.Combine(dllDir, "MCP", "RTK.McpServer.exe"),
                Path.Combine(dllDir, "..", "MCP", "RTK.McpServer.exe"),
                Path.Combine(ResolveDataDir(), "..", "RTK.McpServer.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RTK MCP OneClick", "RTK.McpServer.exe")
            };
            foreach (string c in candidates)
            {
                try
                {
                    string full = Path.GetFullPath(c);
                    if (File.Exists(full)) return full;
                }
                catch { }
            }
            return "";
        }

        public static McpStatusInfo GetStatus()
        {
            string dataDir = ResolveDataDir();
            string stateFile = Path.Combine(dataDir, "state", "state-autocad.json");
            string tokenFile = Path.Combine(dataDir, "state", "token-autocad.txt");
            string rtkBundle = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Autodesk", "ApplicationPlugins", "RTK.McpBridge.bundle");

            bool enabled = false, readOnly = false;
            try
            {
                if (File.Exists(stateFile))
                {
                    string json = File.ReadAllText(stateFile, Encoding.UTF8);
                    using (var doc = JsonDocument.Parse(json))
                    {
                        if (doc.RootElement.TryGetProperty("enabled", out var eProp))
                            enabled = eProp.GetBoolean();
                        if (doc.RootElement.TryGetProperty("readOnly", out var rProp))
                            readOnly = rProp.GetBoolean();
                    }
                }
            }
            catch { }

            if (!File.Exists(tokenFile)) enabled = false;

            string srv = ResolveServerExePath();
            return new McpStatusInfo
            {
                Enabled = enabled,
                ReadOnly = readOnly,
                BridgeInstalled = Directory.Exists(rtkBundle),
                ServerFound = !string.IsNullOrEmpty(srv),
                DataDir = dataDir,
                ServerExePath = srv
            };
        }

        public static string SetMcpState(bool enabled, bool readOnly)
        {
            try
            {
                string dataDir = ResolveDataDir();
                string stateDir = Path.Combine(dataDir, "state");
                Directory.CreateDirectory(stateDir);

                string stateFile = Path.Combine(stateDir, "state-autocad.json");
                string tokenFile = Path.Combine(stateDir, "token-autocad.txt");

                if (enabled)
                {
                    if (!File.Exists(tokenFile) || string.IsNullOrWhiteSpace(File.ReadAllText(tokenFile, Encoding.UTF8)))
                    {
                        byte[] bytes = new byte[32];
                        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                        var sb = new StringBuilder(64);
                        foreach (byte b in bytes) sb.Append(b.ToString("x2"));
                        File.WriteAllText(tokenFile, sb.ToString(), new UTF8Encoding(false));
                    }
                }
                else
                {
                    try { if (File.Exists(tokenFile)) File.Delete(tokenFile); } catch { }
                }

                string stateJson = $"{{\n  \"enabled\": {(enabled ? "true" : "false")},\n  \"readOnly\": {(readOnly ? "true" : "false")},\n  \"updatedAt\": \"{DateTime.UtcNow:O}\"\n}}";
                File.WriteAllText(stateFile, stateJson, new UTF8Encoding(false));

                if (!enabled)
                    return "Đã TẮT AI MCP (ngắt kết nối an toàn khỏi AutoCAD).";
                return readOnly
                    ? "Đã BẬT AI MCP (Chế độ CHỈ ĐỌC — AI chỉ xem/soát lỗi, không sửa bản vẽ)."
                    : "Đã BẬT AI MCP (Sẵn sàng — AI vẽ trực tiếp chuẩn VTARCH qua RTK.AcadBridge)!";
            }
            catch (Exception ex)
            {
                return "Lỗi bật/tắt AI MCP: " + ex.Message;
            }
        }

        public static string ConfigureAiClient(bool isAntigravity)
        {
            string serverExe = ResolveServerExePath();
            if (string.IsNullOrEmpty(serverExe))
                return "Không tìm thấy RTK.McpServer.exe! Hãy chạy Install-VTARCH-BlockStudio.bat bản v7.0 trước.";

            // Also ensure MCP is enabled with a valid token
            var st = GetStatus();
            SetMcpState(true, st.ReadOnly);

            try
            {
                string configPath;
                if (isAntigravity)
                {
                    string geminiDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "config");
                    Directory.CreateDirectory(geminiDir);
                    configPath = Path.Combine(geminiDir, "mcp_config.json");
                }
                else
                {
                    string claudeDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude");
                    Directory.CreateDirectory(claudeDir);
                    configPath = Path.Combine(claudeDir, "claude_desktop_config.json");
                }

                JsonObject root = null;
                if (File.Exists(configPath))
                {
                    try { root = JsonNode.Parse(File.ReadAllText(configPath, Encoding.UTF8)) as JsonObject; }
                    catch { }
                }
                if (root == null) root = new JsonObject();

                var servers = root["mcpServers"] as JsonObject;
                if (servers == null)
                {
                    servers = new JsonObject();
                    root["mcpServers"] = servers;
                }

                var entry = new JsonObject
                {
                    ["command"] = serverExe,
                    ["args"] = new JsonArray("--host", "autocad"),
                    ["env"] = new JsonObject
                    {
                        ["RTK_MCP_OWNER"] = "RTK MCP OneClick"
                    }
                };
                servers["rtk-autocad"] = entry;

                var opts = new JsonSerializerOptions { WriteIndented = true };
                File.WriteAllText(configPath, root.ToJsonString(opts), new UTF8Encoding(false));

                string clientName = isAntigravity ? "Google Antigravity" : "Claude Desktop";
                return $"Đã kết nối & BẬT AI MCP cho {clientName}! Khởi động lại {clientName} để AI vẽ trực tiếp trên AutoCAD.";
            }
            catch (Exception ex)
            {
                return "Lỗi cấu hình AI Client: " + ex.Message;
            }
        }
    }
}
