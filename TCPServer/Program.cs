using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TCPServerApp
{
    public class EncryptionHelper
    {
        private static readonly byte[] Key = Encoding.UTF8.GetBytes("1234567890123456"); 
        private static readonly byte[] IV = Encoding.UTF8.GetBytes("1234567890123456");  

        public static string Encrypt(string plainText)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = Key;
                aes.IV = IV;

                using (var encryptor = aes.CreateEncryptor())
                using (var ms = new MemoryStream())
                using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                {
                    byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
                    cs.Write(plainBytes, 0, plainBytes.Length);
                    cs.FlushFinalBlock();
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
        }

        public static string Decrypt(string cipherText)
        {
            try
            {
                using (var aes = Aes.Create())
                {
                    aes.Key = Key;
                    aes.IV = IV;

                    using (var decryptor = aes.CreateDecryptor())
                    using (var ms = new MemoryStream(Convert.FromBase64String(cipherText)))
                    using (var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read))
                    using (var sr = new StreamReader(cs))
                    {
                        return sr.ReadToEnd();
                    }
                }
            }
            catch
            {
                return cipherText; // Return original if decryption fails
            }
        }
    }

    public class TCPServer
    {
        private Dictionary<string, Dictionary<string, int>> serverCollection;
        private TcpListener tcpListener;
        private bool isRunning;

        private TCPServer(Dictionary<string, Dictionary<string, int>> data)
        {
            this.serverCollection = data;
        }

        public static TCPServer Create(string configFilePath)
        {
            try
            {
                Console.WriteLine($"Loading configuration from {configFilePath}...");
                string jsonString = File.ReadAllText(configFilePath);
                var data = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, int>>>(jsonString);

                if (data == null || data.Count == 0)
                {
                    Console.WriteLine("Error: Configuration file is empty or invalid. Shutting down.");
                    return null;
                }

                Console.WriteLine("Configuration loaded successfully.");
                return new TCPServer(data);
            }
            catch (FileNotFoundException)
            {
                Console.WriteLine($"Error: Configuration file not found at '{configFilePath}'. Make sure it exists and is set to 'Copy to Output Directory'.");
                return null;
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"Error parsing configuration file: {ex.Message}");
                return null;
            }
        }

        public void Start(IPAddress ipAddress, int port)
        {
            tcpListener = new TcpListener(ipAddress, port);
            tcpListener.Start();
            isRunning = true;

            Console.WriteLine($"Server started on {ipAddress}:{port}");
            Console.WriteLine("Waiting for client connections...");
            Task.Run(() => ListenForClients());
        }

        private async Task ListenForClients()
        {
            while (isRunning)
            {
                try
                {
                    var tcpClient = await tcpListener.AcceptTcpClientAsync();
                    Console.WriteLine($"Client connected: {tcpClient.Client.RemoteEndPoint}");
                    _ = Task.Run(() => HandleClient(tcpClient));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error accepting client: {ex.Message}");
                }
            }
        }

        private async Task HandleClient(TcpClient tcpClient)
        {
            NetworkStream clientStream = tcpClient.GetStream();
            byte[] message = new byte[4096];

            try
            {
                while (tcpClient.Connected)
                {
                    int bytesRead = await clientStream.ReadAsync(message, 0, 4096);

                    if (bytesRead == 0)
                    {
                        break; 
                    }

                    string encryptedRequest = Encoding.UTF8.GetString(message, 0, bytesRead);
                    string request = EncryptionHelper.Decrypt(encryptedRequest);

                    Console.WriteLine($"Received encrypted message from client: {encryptedRequest}");
                    Console.WriteLine($"Decrypted message: {request}");

                    await ProcessClientRequest(request, clientStream);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error handling client: {ex.Message}");
            }
            finally
            {
                tcpClient.Close();
                Console.WriteLine("Client disconnected");
            }
        }

        private async Task ProcessClientRequest(string request, NetworkStream clientStream)
        {
            if (request.Trim().ToUpper() == "GET_CONFIG")
            {
                Console.WriteLine("Received config request. Sending server collection.");
                string jsonConfig = JsonSerializer.Serialize(serverCollection);
                await SendEncryptedMessage(clientStream, jsonConfig);
                return;
            }

            string[] parts = request.Split('-');
            if (parts.Length != 2)
            {
                await SendEncryptedMessage(clientStream, "EMPTY");
                return;
            }

            string setName = parts[0];
            string keyName = parts[1];

            if (serverCollection.ContainsKey(setName) && serverCollection[setName].ContainsKey(keyName))
            {
                int repeatCount = serverCollection[setName][keyName];
                Console.WriteLine($"Found {setName}-{keyName}, sending {repeatCount} time messages");

                await SendEncryptedMessage(clientStream, $"COUNT:{repeatCount}");

                for (int i = 0; i < repeatCount; i++)
                {
                    string currentTime = DateTime.Now.ToString("dd-MM-yyyy HH:mm:ss");
                    await SendEncryptedMessage(clientStream, currentTime);
                    if (i < repeatCount - 1)
                    {
                        await Task.Delay(1000);
                    }
                }
            }
            else
            {
                Console.WriteLine($"Key {setName}-{keyName} not found, sending EMPTY");
                await SendEncryptedMessage(clientStream, "EMPTY");
            }
        }

        private async Task SendEncryptedMessage(NetworkStream stream, string message)
        {
            string encryptedMessage = EncryptionHelper.Encrypt(message);
            byte[] data = Encoding.UTF8.GetBytes(encryptedMessage + "\n");
            await stream.WriteAsync(data, 0, data.Length);
            Console.WriteLine($"Sent encrypted message: {encryptedMessage}");
            Console.WriteLine($"Original message: {message}");
        }

        public void Stop()
        {
            isRunning = false;
            tcpListener?.Stop();
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== TCP Server ===");

          
            var server = TCPServer.Create("config.json");
            if (server == null)
            {
                Console.WriteLine("Server failed to start. Press any key to exit.");
                Console.ReadKey();
                return;
            }

           
            Console.Write("Enter IP Address (press Enter for localhost): ");
            string ipInput = Console.ReadLine();
            IPAddress ipAddress = string.IsNullOrEmpty(ipInput) ? IPAddress.Any : IPAddress.Parse(ipInput);

            Console.Write("Enter Port Number (default 8080): ");
            string portInput = Console.ReadLine();
            int port = string.IsNullOrEmpty(portInput) ? 8080 : int.Parse(portInput);

           
            server.Start(ipAddress, port);

            Console.WriteLine("Press 'q' to quit the server...");
            while (true)
            {
                var key = Console.ReadKey(true);
                if (key.KeyChar == 'q' || key.KeyChar == 'Q')
                {
                    break;
                }
            }

            server.Stop();
            Console.WriteLine("Server stopped.");
        }
    }
}