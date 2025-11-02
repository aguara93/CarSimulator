using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Net.Http;

namespace CarSimulator
{
    internal class Car
    {
        // Connecting to ThingSpeak
        private const string ThingSpeakApiKey = "P82NQIO5XOCT1AIA\r\n";
        private const string ThingSpeakUrl = "https://api.thingspeak.com/update";

        // These constants can be adjusted to change the simulation's behavior.
        private const double MaxFuelConsumptionPerSecond = 0.005; // liters per second
        private const int IdleRpm = 800;
        private const int MaxRpm = 6000;
        private const int MinSpeed = 0;
        private const int MaxSpeed = 120; // km/h
        private const int UpdateIntervalSeconds = 15;
        private const int TripDurationMinutes = 10;

        // Instance variables to track the car's state
        private double _currentSpeed = 0;
        private double _currentRpm = IdleRpm;
        private double _currentFuelLevel = 100.0; // Starts at 100%
        private readonly Random _random = new Random();
        private readonly HttpClient _httpClient = new HttpClient();

        // Previous speed for risky event detection
        private double _previousSpeed = 0;

        // Represents a single telemetry data point
        private class TelemetryData
        {
            public double Speed { get; set; }

            public double Rpm { get; set; }

            public double FuelLevel { get; set; }

            public double EngineTemp { get; set; }
        }

        // Main simulation loop
        public async Task StartSimulationAsync()
        {
            Console.WriteLine("Starting car telemetry simulation...");
            var startTime = DateTime.Now;

            while ((DateTime.Now - startTime).TotalMinutes < TripDurationMinutes)
            {
                SimulateTrip();

                var data = new TelemetryData
                {
                    Speed = Math.Round(_currentSpeed, 2),
                    Rpm = Math.Round(_currentRpm, 2),
                    FuelLevel = Math.Round(_currentFuelLevel, 2),
                    EngineTemp = Math.Round(GenerateEngineTemperature(), 2)
                };

                Console.WriteLine($"{DateTime.Now:HH:mm:ss} | Speed: {data.Speed:F0} km/h | RPM: {data.Rpm:F0} | Fuel: {data.FuelLevel:F1}% | Temp: {data.EngineTemp:F1}°C");

                // Detect risky events before sending
                DetectEvents(data);

                await SendToThingSpeakAsync(data);
                await Task.Delay(TimeSpan.FromSeconds(UpdateIntervalSeconds));
            }
            Console.WriteLine("Simulation ended.");
        }

        // Detects and logs risky events based on telemetry data
        private void DetectEvents(TelemetryData data)
        {
            // Aggressive acceleration or braking - change > 33km/h in one interval (15s)
            double speedChange = Math.Abs(data.Speed - _previousSpeed);
            if (speedChange > 33)
            {
                Console.WriteLine("Event Detected: Aggressive acceleration/braking!");
            }
            // High RPM - above 5039 RPM
            if (data.Rpm > 5039)
            {
                Console.WriteLine("Event Detected: High RPM!");
            }
            // Low fuel - below 9%
            if (data.FuelLevel < 9)
            {
                Console.WriteLine("Event Detected: Low fuel level!");
            }
            // Overheating - above 103°C
            if (data.EngineTemp > 103)
            {
                Console.WriteLine("Event Detected: Engine overheating!");
            }
            // Sudden stop - speed drops to 0 from above 23 km/h
            if (_previousSpeed > 23 && data.Speed == 0)
            {
                Console.WriteLine("Event Detected: Sudden stop!");
            }
            // Update previous values for next event detection
            _previousSpeed = data.Speed;
        }

        // Sends telemetry data to ThingSpeak
        private async Task SendToThingSpeakAsync(TelemetryData data)
        {
            if (string.IsNullOrWhiteSpace(ThingSpeakApiKey) || string.IsNullOrWhiteSpace(ThingSpeakUrl))
            {
                Console.WriteLine("ThingSpeak configuration missing. Please check API key and URL.");
                return;
            }

            var content = new FormUrlEncodedContent(new[]
            {
        new KeyValuePair<string, string>("api_key", ThingSpeakApiKey.Trim()),
        new KeyValuePair<string, string>("field1", data.Speed.ToString("F2")),
        new KeyValuePair<string, string>("field2", data.Rpm.ToString("F2")),
        new KeyValuePair<string, string>("field3", data.FuelLevel.ToString("F2")),
        new KeyValuePair<string, string>("field4", data.EngineTemp.ToString("F2"))
    });

            try
            {
                var response = await _httpClient.PostAsync(ThingSpeakUrl, content);

                if (response.IsSuccessStatusCode)
                {
                    Console.WriteLine("Telemetry successfully sent to ThingSpeak.");
                }
                else
                {
                    var error = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"ThingSpeak returned {response.StatusCode}: {error}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sending data to ThingSpeak: {ex.Message}");
            }
        }


        // Simulates the car's movement and state changes
        private void SimulateTrip()
        {
            // Simple state machine for the trip: Idle -> Accelerate -> Cruise -> Decelerate -> Idle
            string tripPhase;
            if (_currentSpeed < 30)
            {
                tripPhase = "Accelerating";
            }
            else if (_currentSpeed < 90)
            {
                tripPhase = "Cruising";
            }
            else
            {
                tripPhase = "Decelerating";
            }

            // Occasionally simulate aggressive driving (1 in 10 updates)
            bool aggressive = _random.Next(0, 10) == 0;

            // Adjust speed and RPM based on the current phase
            switch (tripPhase)
            {
                case "Accelerating":
                    // Normal acceleration
                    _currentSpeed += _random.Next(2, 5);

                    // Occasionally simulate sudden aggressive acceleration
                    if (_random.NextDouble() < 0.33) // 33% chance
                    {
                        double burst = _random.Next(15, 40);
                        _currentSpeed += burst;
                        Console.WriteLine($"Aggressive acceleration simulated (+{burst} km/h)!");
                    }

                    _currentRpm = CalculateRpm(_currentSpeed);
                    break;

                case "Cruising":
                    _currentSpeed += _random.NextDouble() * 2 - 1;
                    _currentRpm = CalculateRpm(_currentSpeed);
                    break;

                case "Decelerating":
                    _currentSpeed -= _random.Next(2, 5);

                    // Occasionally simulate sudden braking
                    if (_random.NextDouble() < 0.33) // 33% chance
                    {
                        double drop = _random.Next(15, 40);
                        _currentSpeed = Math.Max(0, _currentSpeed - drop);
                        Console.WriteLine($"Sudden braking simulated (-{drop} km/h)!");
                    }

                    _currentRpm = CalculateRpm(_currentSpeed);
                    break;
            }

            // Clamp speed to a realistic range
            _currentSpeed = Math.Max(MinSpeed, Math.Min(MaxSpeed, _currentSpeed));
            _currentRpm = Math.Max(IdleRpm, _currentRpm);

            // Calculate fuel consumption based on speed and RPM
            double consumptionRate = (_currentSpeed / MaxSpeed) * (_currentRpm / MaxRpm) * MaxFuelConsumptionPerSecond;
            _currentFuelLevel -= consumptionRate * UpdateIntervalSeconds;
            _currentFuelLevel = Math.Max(0, _currentFuelLevel);

            // Occasionally overheat
            if (aggressive && _random.Next(0, 3) == 0)
            {
                double overheatTemp = 104 + _random.NextDouble() * 6; // 104–110°C
                Console.WriteLine($"Engine overheating simulated: {overheatTemp:F1}°C");
            }
        }

        // A simple function to calculate RPM based on speed for a more realistic feel
        private double CalculateRpm(double speed)
        {
            if (speed < 1)
            {
                return IdleRpm;
            }
            // A simple linear relationship for simulation purposes
            return IdleRpm + (speed / MaxSpeed) * (MaxRpm - IdleRpm);
        }

        // Generates a realistic engine temperature based on speed
        private double GenerateEngineTemperature()
        {
            // Engine runs hotter at higher RPM/speed
            double baseTemp = 85;
            double speedFactor = _currentSpeed / MaxSpeed;
            double temp = baseTemp + (speedFactor * _random.Next(0, 15));
            return Math.Max(80, Math.Min(110, temp));
        }

    }
}