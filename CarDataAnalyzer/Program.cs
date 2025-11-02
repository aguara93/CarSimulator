using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace CarDataAnalyzer
{
    internal class Program
    {
        private const string ThingSpeakChannelId = "3136010";
        private const string ReadApiKey = "O8VDJ8HBC5PTQ73Y";
        private static readonly string ThingSpeakUrl =
            $"https://api.thingspeak.com/channels/{ThingSpeakChannelId}/feeds.json?results=100";

        static async Task Main(string[] args)
        {
            Console.WriteLine("Waiting 3 minutes for simulator to send data...");
            
            await Task.Delay(TimeSpan.FromMinutes(3));

            Console.WriteLine("Fetching telemetry data from ThingSpeak...");

            try
            {
                using HttpClient client = new HttpClient();

                var url = !string.IsNullOrEmpty(ReadApiKey) ? $"{ThingSpeakUrl}&api_key={ReadApiKey}" : ThingSpeakUrl;

                var response = await client.GetStringAsync(url);

                var data = JsonDocument.Parse(response);
                var feeds = data.RootElement.GetProperty("feeds");

                if (feeds.GetArrayLength() == 0)
                {
                    Console.WriteLine("No data found. Make sure your car simulation has sent data.");
                    return;
                }

                double totalSpeed = 0, totalRpm = 0, totalFuel = 0, totalTemp = 0;
                int count = 0;
                int aggressiveEvents = 0, overheatingEvents = 0;

                double? previousSpeed = null;

                foreach (var feed in feeds.EnumerateArray())
                {
                    double speed = Parse(feed.GetProperty("field1").GetString());
                    double rpm = Parse(feed.GetProperty("field2").GetString());
                    double fuel = Parse(feed.GetProperty("field3").GetString());
                    double temp = Parse(feed.GetProperty("field4").GetString());

                    totalSpeed += speed;
                    totalRpm += rpm;
                    totalFuel += fuel;
                    totalTemp += temp;
                    count++;

                    // Detect events
                    if (previousSpeed != null && Math.Abs(speed - previousSpeed.Value) > 33)
                        aggressiveEvents++;

                    if (temp > 103)
                        overheatingEvents++;

                    previousSpeed = speed;
                }

                Console.WriteLine("\n--- Telemetry Summary (last 100 points) ---");
                Console.WriteLine($"Average Speed: {totalSpeed / count:F1} km/h");
                Console.WriteLine($"Average RPM:   {totalRpm / count:F0}");
                Console.WriteLine($"Average Fuel:  {totalFuel / count:F1}%");
                Console.WriteLine($"Average Temp:  {totalTemp / count:F1} °C");
                Console.WriteLine();
                Console.WriteLine($"Aggressive driving events: {aggressiveEvents}");
                Console.WriteLine($"Overheating events:        {overheatingEvents}");
                Console.WriteLine("------------------------------------------");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error fetching or analyzing data: {ex.Message}");
            }

            Console.WriteLine("\nAnalysis complete. Press any key to exit.");
            Console.ReadKey();
        }

        private static double Parse(string? value)
        {
            if (double.TryParse(value, out double result))
                return result;
            return 0;
        }
    }
}
