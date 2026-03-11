using System;
using System.Collections.Generic;
using System.Linq;

namespace TaxiSystem
{
    // Перечисления
    public enum CarCategory { Economy, Comfort, Business }
    public enum OrderStatus { Created, Assigned, InProgress, Completed, Cancelled }
    public enum TariffType { Econom, Comfort, Business }

    // Record для неизменяемых координат
    public record Location(double Latitude, double Longitude)
    {
        public double DistanceTo(Location other)
        {
            // Упрощённое расстояние (градусы -> км)
            double dx = Latitude - other.Latitude;
            double dy = Longitude - other.Longitude;
            return Math.Sqrt(dx * dx + dy * dy) * 111.0;
        }
    }

    // Абстрактный класс Person (абстрактный метод GetInfo)
    public abstract class Person
    {
        public string Name { get; set; }
        public string Phone { get; set; }
        public double Rating { get; set; }

        protected Person(string name, string phone)
        {
            Name = name;
            Phone = phone;
            Rating = 5.0; // начальный рейтинг
        }

        public abstract string GetInfo();

        public override bool Equals(object? obj)
        {
            if (obj is not Person other) return false;
            return Name == other.Name && Phone == other.Phone;
        }

        public override int GetHashCode() => HashCode.Combine(Name, Phone);

        public override string ToString() => $"{Name} (тел.{Phone}, рейтинг: {Rating:F1})";
    }

    // Класс Пассажир
    public class Passenger : Person
    {
        public List<Order> OrderHistory { get; } = new();

        public Passenger(string name, string phone) : base(name, phone) { }

        public override string GetInfo() => $"Пассажир: {Name}, рейтинг: {Rating:F1}, заказов: {OrderHistory.Count}";

        // Метод создания заказа
        public Order MakeOrder(Location from, Location to, TariffType tariffType, ITaxiService taxiService)
        {
            var order = new Order(this, from, to, tariffType);
            Console.WriteLine($"[Состояние] Пассажир {Name} создал заказ #{order.Id} (тариф {tariffType})");
            try
            {
                taxiService.ProcessOrder(order);
                OrderHistory.Add(order);
                Console.WriteLine($"[Состояние] Заказ #{order.Id} добавлен в историю пассажира {Name}");
            }
            catch (NoAvailableDriversException ex)
            {
                Console.WriteLine($"   Ошибка: {ex.Message}");
                order.Cancel();
            }
            return order;
        }
    }

    // Класс Водитель
    public class Driver : Person
    {
        public Car Car { get; set; }
        public bool IsAvailable { get; set; } = true;
        public Location CurrentLocation { get; set; }
        public List<Order> CompletedOrders { get; } = new();

        public Driver(string name, string phone, Car car, Location location) : base(name, phone)
        {
            Car = car;
            CurrentLocation = location;
        }

        public override string GetInfo() => $"Водитель: {Name}, авто: {Car}, рейтинг: {Rating:F1}";

        // Вложенный класс-компаратор для сортировки по рейтингу
        public class DriverComparer : IComparer<Driver>
        {
            public int Compare(Driver? x, Driver? y)
            {
                if (x == null || y == null) return 0;
                return y.Rating.CompareTo(x.Rating); // по убыванию
            }
        }

        // Принятие заказа
        public void AcceptOrder(Order order)
        {
            if (!IsAvailable)
                throw new InvalidOperationException("Водитель занят");

            IsAvailable = false;
            Console.WriteLine($"[Состояние] Водитель {Name} стал недоступен (занят заказом #{order.Id})");
            order.AssignDriver(this);

            // Локальная функция для обновления рейтинга после поездки
            void UpdateRatingAfterTrip()
            {
                double oldRating = Rating;
                Random rnd = new();
                Rating += (rnd.NextDouble() - 0.5) * 0.2;
                if (Rating < 0) Rating = 0;
                if (Rating > 5) Rating = 5;
                Console.WriteLine($"[Состояние] Рейтинг водителя {Name} изменился: {oldRating:F2} -> {Rating:F2}");
            }

            // Здесь мы имитируем, что после завершения поездки рейтинг обновится.
            // В реальности это вызовется позже, но для наглядности вызовем после завершения поездки.
            // В методе CompleteTrip мы вызовем эту функцию.
        }

        // Завершение заказа (вызывается из Order.CompleteTrip)
        public void FinishOrder(Order order)
        {
            CompletedOrders.Add(order);
            IsAvailable = true;
            Console.WriteLine($"[Состояние] Водитель {Name} снова доступен, завершён заказ #{order.Id}");
            // Обновляем рейтинг
            double oldRating = Rating;
            Random rnd = new();
            Rating += (rnd.NextDouble() - 0.5) * 0.2;
            if (Rating < 0) Rating = 0;
            if (Rating > 5) Rating = 5;
            Console.WriteLine($"[Состояние] Рейтинг водителя {Name} изменился: {oldRating:F2} -> {Rating:F2}");
        }
    }

    // Класс Автомобиль
    public class Car
    {
        public string Brand { get; set; }
        public string Model { get; set; }
        public CarCategory Category { get; set; }
        public string LicensePlate { get; set; }

        public Car(string brand, string model, CarCategory category, string licensePlate)
        {
            Brand = brand;
            Model = model;
            Category = category;
            LicensePlate = licensePlate;
        }

        public override string ToString() => $"{Brand} {Model} ({Category})";
    }

    // Класс Заказ
    public class Order
    {
        private static int _nextId = 1;
        public int Id { get; }
        public Passenger Passenger { get; }
        public Driver? Driver { get; private set; }
        public Location Pickup { get; }
        public Location Destination { get; }
        public TariffType Tariff { get; }
        public OrderStatus Status { get; private set; }
        public DateTime CreatedAt { get; }
        public DateTime? AcceptedAt { get; private set; }
        public DateTime? CompletedAt { get; private set; }

        public Order(Passenger passenger, Location pickup, Location destination, TariffType tariff)
        {
            Id = _nextId++;
            Passenger = passenger;
            Pickup = pickup;
            Destination = destination;
            Tariff = tariff;
            Status = OrderStatus.Created;
            CreatedAt = DateTime.Now;
        }

        public void AssignDriver(Driver driver)
        {
            if (Status != OrderStatus.Created)
                throw new InvalidOperationException("Заказ уже обработан");
            Driver = driver;
            Status = OrderStatus.Assigned;
            AcceptedAt = DateTime.Now;
            Console.WriteLine($"[Состояние] Заказ #{Id} получил статус Assigned, водитель {driver.Name}");
        }

        public void StartTrip()
        {
            if (Status != OrderStatus.Assigned)
                throw new InvalidOperationException("Нельзя начать поездку в этом статусе");
            Status = OrderStatus.InProgress;
            Console.WriteLine($"[Состояние] Заказ #{Id} начат, статус InProgress");
        }

        public void CompleteTrip()
        {
            if (Status != OrderStatus.InProgress)
                throw new InvalidOperationException("Нельзя завершить поездку в этом статусе");
            Status = OrderStatus.Completed;
            CompletedAt = DateTime.Now;
            Console.WriteLine($"[Состояние] Заказ #{Id} завершён, статус Completed");
            if (Driver != null)
            {
                Driver.FinishOrder(this); // водитель обновит рейтинг и станет доступен
            }
        }

        public void Cancel()
        {
            if (Status is OrderStatus.Completed or OrderStatus.Cancelled)
                throw new InvalidOperationException("Заказ уже завершён или отменён");
            Status = OrderStatus.Cancelled;
            Console.WriteLine($"[Состояние] Заказ #{Id} отменён");
            if (Driver != null)
            {
                Driver.IsAvailable = true;
                Console.WriteLine($"[Состояние] Водитель {Driver.Name} снова доступен (из-за отмены заказа)");
            }
        }

        public override bool Equals(object? obj) => obj is Order order && Id == order.Id;
        public override int GetHashCode() => Id.GetHashCode();
        public override string ToString() => $"Заказ #{Id}: {Passenger.Name} -> {Status} по тарифу {Tariff}";
    }

    // Интерфейс службы такси
    public interface ITaxiService
    {
        void ProcessOrder(Order order);
        double CalculatePrice(Order order);
        List<Driver> FindAvailableDrivers(Location near, CarCategory? category = null);
    }

    // Проверяемое исключение (пользовательское)
    public class NoAvailableDriversException : Exception
    {
        public NoAvailableDriversException(string message) : base(message) { }
        public override string Message => $"Нет свободных водителей: {base.Message}";
    }

    // Реализация службы такси
    public class TaxiService : ITaxiService
    {
        private readonly List<Driver> _drivers;
        private readonly List<Order> _orders;

        public TaxiService(List<Driver> drivers, List<Order> orders)
        {
            _drivers = drivers;
            _orders = orders;
        }

        public List<Driver> FindAvailableDrivers(Location near, CarCategory? category = null)
        {
            var query = _drivers.Where(d => d.IsAvailable);
            if (category.HasValue)
                query = query.Where(d => d.Car.Category == category.Value);
            // сортировка по близости (упрощённо)
            return query.OrderBy(d => d.CurrentLocation.DistanceTo(near)).ToList();
        }

        public double CalculatePrice(Order order)
        {
            double distance = order.Pickup.DistanceTo(order.Destination);
            // Если расстояние нулевое – демонстрация непроверяемого исключения
            if (distance == 0)
                throw new DivideByZeroException("Расстояние не может быть нулевым");

            double basePrice = order.Tariff switch
            {
                TariffType.Econom => 100,
                TariffType.Comfort => 150,
                TariffType.Business => 200,
                _ => 100
            };
            return basePrice + distance * 20;
        }

        public void ProcessOrder(Order order)
        {
            // Проверка на null (непроверяемое исключение)
            if (order == null)
                throw new ArgumentNullException(nameof(order));

            // Поиск подходящего водителя
            var available = FindAvailableDrivers(order.Pickup, order.Tariff switch
            {
                TariffType.Econom => CarCategory.Economy,
                TariffType.Comfort => CarCategory.Comfort,
                TariffType.Business => CarCategory.Business,
                _ => null
            });

            if (!available.Any())
                throw new NoAvailableDriversException($"Для тарифа {order.Tariff} нет свободных машин");

            // Выбираем первого свободного (самого близкого)
            var driver = available.First();
            driver.AcceptOrder(order);
            _orders.Add(order);
            Console.WriteLine($"   [Служба] Водитель {driver.Name} назначен на заказ #{order.Id}");
        }
    }

    // Программа для демонстрации
    class Program
    {
        static void Main()
        {
            Console.WriteLine("=== Симуляция работы такси (с отслеживанием состояния) ===\n");

            // Создаём коллекции (использование коллекций)
            var drivers = new List<Driver>();
            var orders = new List<Order>();

            // Генерируем водителей со случайными параметрами
            Random rnd = new();
            string[] names = { "Антон", "Борис", "Виктор", "Галина", "Дмитрий" };
            string[] carBrands = { "Toyota", "Hyundai", "Kia", "Skoda", "Renault" };
            string[] models = { "Camry", "Solaris", "Rio", "Octavia", "Logan" };

            for (int i = 0; i < 5; i++)
            {
                var car = new Car(
                    carBrands[rnd.Next(carBrands.Length)],
                    models[rnd.Next(models.Length)],
                    (CarCategory)rnd.Next(0, 3),
                    $"A{rnd.Next(100, 999)}XX"
                );
                var location = new Location(
                    55.75 + (rnd.NextDouble() - 0.5) * 0.2,
                    37.62 + (rnd.NextDouble() - 0.5) * 0.2
                );
                var driver = new Driver(
                    names[rnd.Next(names.Length)],
                    $"+7-9{rnd.Next(100, 999)}-{rnd.Next(100, 999)}-{rnd.Next(10, 99)}-{rnd.Next(10, 99)}",
                    car,
                    location
                )
                {
                    Rating = 4.0 + rnd.NextDouble() // от 4 до 5
                };
                drivers.Add(driver);
            }

            Console.WriteLine("Доступные водители (начальное состояние):");
            foreach (var d in drivers)
                Console.WriteLine($"   {d.GetInfo()}");

            // Создаём пассажира
            var passenger = new Passenger("Иван", "+7-999-123-45-67");

            // Создаём экземпляр сервиса такси
            ITaxiService taxiService = new TaxiService(drivers, orders);

            // Сценарий 1: успешный заказ с полным циклом
            Console.WriteLine("\n--- Сценарий 1: Успешный заказ с полным циклом ---");
            Location pickup = new(55.76, 37.61);
            Location dest = new(55.85, 37.50);

            // Выбираем случайный тариф
            TariffType tariff = (TariffType)rnd.Next(0, 3);
            Console.WriteLine($"Пассажир Иван выбрал тариф: {tariff}");

            Order order1 = passenger.MakeOrder(pickup, dest, tariff, taxiService);

            // Если заказ успешно создан и назначен водитель, имитируем поездку
            if (order1.Status == OrderStatus.Assigned)
            {
                order1.StartTrip();       // начало поездки
                // Имитация времени поездки
                System.Threading.Thread.Sleep(500);
                order1.CompleteTrip();    // завершение поездки
            }

            // Сценарий 2: заказ, который не может быть выполнен (нет водителей)
            Console.WriteLine("\n--- Сценарий 2: Попытка заказа, когда все водители заняты ---");
            // Сделаем всех водителей временно недоступными
            foreach (var d in drivers) d.IsAvailable = false;
            // Попытка заказа
            Order order2 = passenger.MakeOrder(pickup, dest, TariffType.Comfort, taxiService);
            // Вернём доступность (для чистоты)
            foreach (var d in drivers) d.IsAvailable = true;

            // Сценарий 3: демонстрация непроверяемого исключения (нулевое расстояние)
            Console.WriteLine("\n--- Сценарий 3: Попытка расчёта стоимости с нулевым расстоянием ---");
            try
            {
                Location same = new(55.76, 37.61);
                Order badOrder = new(passenger, same, same, TariffType.Econom);
                double price = taxiService.CalculatePrice(badOrder); // DivideByZeroException
            }
            catch (DivideByZeroException ex)
            {
                Console.WriteLine($"   Перехвачено DivideByZeroException: {ex.Message}");
            }

            // Демонстрация использования вложенного класса-компаратора
            Console.WriteLine("\n--- Сортировка водителей по рейтингу (вложенный класс DriverComparer) ---");
            drivers.Sort(new Driver.DriverComparer());
            foreach (var d in drivers)
                Console.WriteLine($"   {d.Name} – рейтинг {d.Rating:F2}");

            // Демонстрация анонимного типа
            var orderInfo = new { order1.Id, order1.Status, PassengerName = order1.Passenger.Name };
            Console.WriteLine($"\nИнформация о заказе (анонимный тип): {orderInfo}");

            // Проверка переопределённых методов Equals/GetHashCode/ToString
            Console.WriteLine("\n--- Сравнение двух заказов ---");
            Order orderCopy = order1; // ссылка
            Console.WriteLine($"order1 equals orderCopy? {order1.Equals(orderCopy)}");
            Console.WriteLine($"order1 HashCode: {order1.GetHashCode()}");
            Console.WriteLine($"order1 ToString: {order1}");

            // Итоговое состояние объектов
            Console.WriteLine("\n=== Итоговое состояние объектов ===");
            Console.WriteLine($"Пассажир Иван: история заказов: {passenger.OrderHistory.Count}");
            foreach (var ord in passenger.OrderHistory)
                Console.WriteLine($"   {ord}");
            Console.WriteLine("Водители после всех операций:");
            foreach (var d in drivers)
                Console.WriteLine($"   {d.GetInfo()}, доступен: {d.IsAvailable}, выполнено заказов: {d.CompletedOrders.Count}");

            Console.WriteLine("\n=== Конец симуляции ===");
        }
    }
}