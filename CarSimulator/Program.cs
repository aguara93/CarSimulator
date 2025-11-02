namespace CarSimulator
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            Car car = new Car();

            // async version
            await car.StartSimulationAsync();

            Console.WriteLine("Your Car Simulation is complete. Press any key to exit.");
            Console.ReadKey();
        }
    }
}
