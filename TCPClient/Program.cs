using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TCPClientApp
{
    public class EncryptionHelper
    {
        private static readonly byte[] aesKey = Encoding.UTF8.GetBytes("1234567890123456"); 
        private static readonly byte[] aesIV = Encoding.UTF8.GetBytes("1234567890123456");  

        public static string Encrypt(string rawText)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = aesKey;
                aes.IV = aesIV;

                using (var encryptor = aes.CreateEncryptor())
                using (var ms = new MemoryStream())
                using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                {
                    byte[] rawBytes = Encoding.UTF8.GetBytes(rawText);
                    cs.Write(rawBytes, 0, rawBytes.Length);
                    cs.FlushFinalBlock();
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
        }

        public static string Decrypt(string cipher)
        {
            try
            {
                using (var aes = Aes.Create())
                {
                    aes.Key = aesKey;
                    aes.IV = aesIV;

                    using (var decryptor = aes.CreateDecryptor())
                    using (var ms = new MemoryStream(Convert.FromBase64String(cipher)))
                    using (var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read))
                    using (var sr = new StreamReader(cs))
                    {
                        return sr.ReadToEnd();
                    }
                }
            }
            catch
            {
                return cipher; 
            }
        }
    }

    public class TCPClient
    {
        private TcpClient tcpClient;
        private NetworkStream clientStream;
        private Dictionary<string, Dictionary<string, int>> serverConfig;

        public async Task<bool> ConnectToServer(string serverIP, int port)
        {
            try
            {
                tcpClient = new TcpClient();
                await tcpClient.ConnectAsync(serverIP, port);
                clientStream = tcpClient.GetStream();

                Console.WriteLine($"Connected to server {serverIP}:{port}");

                await FetchConfiguration();

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to connect to server: {ex.Message}");
                return false;
            }
        }
        private async Task FetchConfiguration()
        {
            await SendRequest("GET_CONFIG", false);
            var streamReader = new StreamReader(clientStream);
            string encryptedConfig = await streamReader.ReadLineAsync(); 

            if (encryptedConfig != null)
            {
                string jsonConfig = EncryptionHelper.Decrypt(encryptedConfig);
                serverConfig = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, int>>>(jsonConfig);
                Console.WriteLine("Successfully received configuration from server.");
            }
            else
            {
                Console.WriteLine("Failed to receive configuration from server.");
            }
        }
        public void DisplayMenu()
        {
            if (serverConfig == null || serverConfig.Count == 0)
            {
                Console.WriteLine("No configuration available from server.");
                return;
            }

            Console.WriteLine("\n=== Available Options ===");
            Console.WriteLine("Available sets and keys:");
            foreach (var set in serverConfig)
            {
                string setName = set.Key;
                string keys = string.Join(", ", set.Value.Select(kvp => $"{kvp.Key}({kvp.Value})"));
                Console.WriteLine($"{setName}: {keys}");
            }

            Console.WriteLine("\nExamples: SetA-One, SetB-Three");
            Console.WriteLine("Type 'quit' to exit");
        }

        public async Task SendRequest(string request, bool log = true)
        {
            try
            {
                string encryptedRequest = EncryptionHelper.Encrypt(request);
                byte[] data = Encoding.UTF8.GetBytes(encryptedRequest);

                if (log)
                {
                    Console.WriteLine($"Sending encrypted message: {encryptedRequest}");
                    Console.WriteLine($"Original message: {request}");
                }

                await clientStream.WriteAsync(data, 0, data.Length);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sending request: {ex.Message}");
            }
        }
        public async Task ReceiveResponses()
        {
            try
            {
                var streamReader = new StreamReader(clientStream);
                Console.WriteLine("\n=== Server Responses ===");

                string encryptedFirstMessage = await streamReader.ReadLineAsync();
                if (encryptedFirstMessage == null) return;

                string firstMessage = EncryptionHelper.Decrypt(encryptedFirstMessage);

                if (!firstMessage.StartsWith("COUNT:"))
                {
                    Console.WriteLine($"Received: {firstMessage}");
                    return;
                }

                try
                {
                    int messageCount = int.Parse(firstMessage.Split(':')[1]);
                    for (int i = 0; i < messageCount; i++)
                    {
                        string encryptedDataMessage = await streamReader.ReadLineAsync();
                        if (encryptedDataMessage == null)
                        {
                            Console.WriteLine("Connection lost while waiting for messages.");
                            break;
                        }
                        string decryptedMessage = EncryptionHelper.Decrypt(encryptedDataMessage);
                        Console.WriteLine($"Received: {decryptedMessage}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error parsing server count message: {ex.Message}");
                }
            }
            catch (IOException)
            {
                Console.WriteLine("Lost the connection to server");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Gettibg an Error while receiving responses: {ex.Message}");
            }
        }

        public void Disconnect()
        {
            try
            {
                clientStream?.Close();
                tcpClient?.Close();
                Console.WriteLine("Disconnected from server");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error during disconnect: {ex.Message}");
            }
        }
    }

    class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("=== TCP Client ===");

            Console.Write("Enter Server IP Address (default: 127.0.0.1): ");
            string serverIP = Console.ReadLine();
            if (string.IsNullOrEmpty(serverIP)) serverIP = "127.0.0.1";

            Console.Write("Enter Server Port (default: 8080): ");
            string portInput = Console.ReadLine();
            int port = string.IsNullOrEmpty(portInput) ? 8080 : int.Parse(portInput);

            var client = new TCPClient();

            bool connected = await client.ConnectToServer(serverIP, port);
            if (!connected)
            {
                Console.WriteLine("Press any key to exit.");
                Console.ReadKey();
                return;
            }

            while (true)
            {
                client.DisplayMenu();

                Console.Write("\nEnter your request like (SetX-Key): ");
                string request = Console.ReadLine();

                if (string.IsNullOrEmpty(request)) continue;
                if (request.ToLower() == "quit") break;

                await client.SendRequest(request);
                await client.ReceiveResponses();
            }

            client.Disconnect();
            Console.WriteLine("Press any key to exit...");
            Console.ReadKey();
        }
    }
}