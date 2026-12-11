using System.Collections.Generic;
using System.Numerics;

namespace Wallpaper;

public sealed class MaterialCalculator(IReadOnlyDictionary<int, decimal> coefficients,
    IReadOnlyDictionary<int, decimal> defects)
{
    public int Calculate(int productTypeId, int materialTypeId, int count,
        decimal first, decimal second, decimal stock)
    {
        if (productTypeId <= 0 || materialTypeId <= 0 || count <= 0 ||
            first <= 0 || second <= 0 || stock < 0 ||
            !coefficients.TryGetValue(productTypeId, out decimal coefficient) || coefficient <= 0 ||
            !defects.TryGetValue(materialTypeId, out decimal defect) || defect < 0 || defect > 100)
            return -1;

        // Точное произведение дробей важно перед округлением вверх:
        // даже очень маленькая положительная нехватка требует одной единицы.
        var demand = Fraction(first) * Fraction(second) * Fraction(coefficient) * count;
        var withDefect = demand * (Fraction(100) + Fraction(defect)) / 100;
        var shortage = withDefect - Fraction(stock);
        BigInteger units = shortage.CeilingOrZero();
        return units > int.MaxValue ? -1 : (int)units;
    }

    private static Ratio Fraction(decimal value)
    {
        // Все входы уже проверены на знак. Decimal хранит 96 бит числа и масштаб.
        var bits = decimal.GetBits(value);
        BigInteger number = ((BigInteger)(uint)bits[2] << 64)
                          + ((BigInteger)(uint)bits[1] << 32) + (uint)bits[0];
        return new Ratio(number, BigInteger.Pow(10, (bits[3] >> 16) & 255));
    }

    private readonly record struct Ratio(BigInteger Top, BigInteger Bottom)
    {
        public static Ratio operator *(Ratio a, Ratio b) => new(a.Top * b.Top, a.Bottom * b.Bottom);
        public static Ratio operator *(Ratio a, int b) => new(a.Top * b, a.Bottom);
        public static Ratio operator /(Ratio a, int b) => new(a.Top, a.Bottom * b);
        public static Ratio operator +(Ratio a, Ratio b) =>
            new(a.Top * b.Bottom + b.Top * a.Bottom, a.Bottom * b.Bottom);
        public static Ratio operator -(Ratio a, Ratio b) =>
            new(a.Top * b.Bottom - b.Top * a.Bottom, a.Bottom * b.Bottom);
        public BigInteger CeilingOrZero() => Top <= 0 ? 0 : (Top + Bottom - 1) / Bottom;
    }
}
