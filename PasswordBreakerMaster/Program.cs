using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace PasswordCrackerMaster
{
    class Program
    {
        private static readonly object _lock = new object();
        private static List<string> _dictionary = new List<string>();
        private static int _currentIndex = 0;
        private static int _chunkSize = 1000; // Gives 1000 words per request
        private static int _totalPasswordsCracked = 0;
        private static Stopwatch _stopwatch;

        static void Main(string[] args)
        {
            Console.WriteLine("--- MASTER SERVER STARTING ---");

            // 1. Load the dictionary into memory
            Console.WriteLine("Loading dictionary...");
            _dictionary = new List<string>(File.ReadAllLines("webster-dictionary.txt"));
            Console.WriteLine($"Loaded {_dictionary.Count} words.");

            // 2. Start the TCP Listener
            TcpListener server = new TcpListener(IPAddress.Any, 7777);
            server.Start();
            Console.WriteLine("Master is listening on Port 7777. Waiting for Workers...");

            _stopwatch = Stopwatch.StartNew();

            // 3. Keep accepting incoming new Workers forever
            while (true)
            {
                TcpClient client = server.AcceptTcpClient();
                Console.WriteLine($"[+] New Worker Connected: {client.Client.RemoteEndPoint}");

                // Spin up a new background task for this specific worker
                Task.Run(() => HandleWorker(client));
            }
        }

        private static void HandleWorker(TcpClient client)
        {
            using (NetworkStream stream = client.GetStream())
            using (StreamReader reader = new StreamReader(stream))
            using (StreamWriter writer = new StreamWriter(stream) { AutoFlush = true })
            {
                try
                {
                    while (true)
                    {
                        string message = reader.ReadLine();
                        if (message == null) break; // Worker disconnected

                        if (message == "READY")
                        {
                            List<string> chunk = GetNextChunk();

                            if (chunk.Count == 0)
                            {
                                writer.WriteLine("END");
                                Console.WriteLine("Dictionary exhausted. Sent END signal to a worker.");
                                break;
                            }
                            else
                            {
                                // Send chunk as comma-separated string
                                writer.WriteLine("CHUNK:" + string.Join(",", chunk));
                            }
                        }
                        else if (message.StartsWith("CRACKED:"))
                        {
                            // message looks like "CRACKED: username password"
                            _totalPasswordsCracked++;
                            string result = message.Substring(8);
                            Console.WriteLine($"\n[SUCCESS] PASSWORD CRACKED: {result}");
                            Console.WriteLine($"Total cracked so far: {_totalPasswordsCracked}. Time elapsed: {_stopwatch.Elapsed}\n");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[-] Worker Disconnected abruptly: {ex.Message}");
                }
            }
        }

        private static List<string> GetNextChunk()
        {
            lock (_lock)
            {
                List<string> chunk = new List<string>();
                int remaining = _dictionary.Count - _currentIndex;

                if (remaining <= 0) return chunk; // Empty list

                int elementsToTake = Math.Min(_chunkSize, remaining);
                chunk = _dictionary.GetRange(_currentIndex, elementsToTake);
                _currentIndex += elementsToTake;

                Console.WriteLine($"Handed out chunk. Progress: {_currentIndex} / {_dictionary.Count}");
                return chunk;
            }
        }
    }
}