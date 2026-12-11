using Wallpaper;
var calc = new MaterialCalculator(new Dictionary<int, decimal> { { 2, 1.1m } }, new Dictionary<int, decimal> { { 2, 3m } });
void Check(int actual, int expected) { if (actual != expected) throw new Exception($"Expected {expected}, got {actual}"); }
Check(calc.Calculate(2, 2, 10, 0.77m, 10m, 5m), 83);
Check(calc.Calculate(2, 2, 10, 0.77m, 10m, 100m), 0);
Check(calc.Calculate(99, 2, 10, 0.77m, 10m, 5m), -1);
Check(calc.Calculate(2, 99, 10, 0.77m, 10m, 5m), -1);
Check(calc.Calculate(2, 2, 0, 0.77m, 10m, 5m), -1);
Check(calc.Calculate(2, 2, 10, 0m, 10m, 5m), -1);
Check(calc.Calculate(2, 2, 10, 0.77m, 10m, -1m), -1);
Check(calc.Calculate(2, 2, 1, 1, -1, 0), -1);
Check(calc.Calculate(2, 2, 1, decimal.MaxValue, 2, 0), -1);
Check(calc.Calculate(2, 2, 1, 0.0000000001m, 0.0000000001m, 0), 1);
var exact = new MaterialCalculator(new Dictionary<int, decimal> { { 1, 1 }, { 2, 0 } },
    new Dictionary<int, decimal> { { 3, 0 }, { 4, 101 }, { 5, -1 }, { 6, 100 } });
Check(exact.Calculate(1, 3, 1, 1, 2, 2), 0);
Check(exact.Calculate(1, 3, 1, 1, 2, 0), 2);
Check(exact.Calculate(1, 3, 1, 1, 2, 0.99m), 2);
Check(exact.Calculate(2, 3, 1, 1, 2, 0), -1);
Check(exact.Calculate(1, 4, 1, 1, 2, 0), -1);
Check(exact.Calculate(1, 5, 1, 1, 2, 0), -1);
Check(exact.Calculate(1, 6, 1, 1, 2, 0), 4);
Check(exact.Calculate(1, 3, int.MaxValue, 1, 1, 0), int.MaxValue);
Check(exact.Calculate(1, 3, 1, 1e-28m, 1e-28m, 0), 1);
Console.WriteLine("19 checks passed");
