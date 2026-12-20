
using System;
using System.Globalization;

namespace FG.Sim
{
    /// <summary>
    /// Kiểu số fixed-point tất định.
    /// Scale = 1000, độ phân giải = 0.001.
    ///
    /// Không sử dụng float, double hoặc UnityEngine.
    /// Phép nhân/chia sử dụng long làm trung gian.
    /// Tràn số sẽ phát sinh OverflowException.
    /// </summary>
    public readonly struct Fix :
        IEquatable<Fix>,
        IComparable<Fix>
    {
        // =========================================
        // 1. CONSTANTS
        // =========================================

        public const int Scale = 1000;

        public static readonly Fix Zero = new Fix(0);
        public static readonly Fix One = new Fix(Scale);
        public static readonly Fix Half = new Fix(Scale / 2);
        public static readonly Fix Epsilon = new Fix(1);

        public static readonly Fix MinValue =
            new Fix(int.MinValue);

        public static readonly Fix MaxValue =
            new Fix(int.MaxValue);

        // Giá trị số nguyên thực sự được lưu trữ.
        public readonly int Raw;

        // =========================================
        // 2. CONSTRUCTION
        // =========================================

        /// <summary>
        /// Constructor nhận giá trị RAW,
        /// không phải giá trị đã quy đổi.
        /// new Fix(1000) tương đương 1.000.
        /// </summary>
        public Fix(int raw)
        {
            Raw = raw;
        }

        public static Fix FromRaw(int raw)
        {
            return new Fix(raw);
        }

        /// <summary>
        /// Chuyển số nguyên thành Fix.
        /// FromInt(5) = Raw 5000.
        /// </summary>
        public static Fix FromInt(int value)
        {
            return new Fix(
                checked(value * Scale)
            );
        }

        /// <summary>
        /// Tạo Fix từ phân số.
        /// FromRatio(3, 2) = 1.500.
        /// Không cần sử dụng số thực.
        /// </summary>
        public static Fix FromRatio(
            int numerator,
            int denominator)
        {
            if (denominator == 0)
            {
                throw new DivideByZeroException(
                    "Fix: denominator cannot be zero."
                );
            }

            long raw =
                (long)numerator * Scale / denominator;

            return new Fix(checked((int)raw));
        }

        // =========================================
        // 3. ADDITION AND SUBTRACTION
        // =========================================

        public static Fix operator +(Fix a, Fix b)
        {
            return new Fix(
                checked(a.Raw + b.Raw)
            );
        }

        public static Fix operator -(Fix a, Fix b)
        {
            return new Fix(
                checked(a.Raw - b.Raw)
            );
        }

        public static Fix operator -(Fix value)
        {
            return new Fix(
                checked(-value.Raw)
            );
        }

        // =========================================
        // 4. MULTIPLICATION
        // =========================================

        public static Fix operator *(Fix a, Fix b)
        {
            long raw =
                (long)a.Raw * b.Raw / Scale;

            return new Fix(checked((int)raw));
        }

        public static Fix operator *(Fix value, int multiplier)
        {
            long raw =
                (long)value.Raw * multiplier;

            return new Fix(checked((int)raw));
        }

        public static Fix operator *(int multiplier, Fix value)
        {
            return value * multiplier;
        }

        // Giữ API Mul tương thích với Blueprint.
        public static Fix Mul(Fix a, Fix b)
        {
            return a * b;
        }

        // =========================================
        // 5. DIVISION
        // =========================================

        public static Fix operator /(Fix a, Fix b)
        {
            if (b.Raw == 0)
            {
                throw new DivideByZeroException(
                    "Fix: cannot divide by zero."
                );
            }

            long raw =
                (long)a.Raw * Scale / b.Raw;

            return new Fix(checked((int)raw));
        }

        public static Fix operator /(Fix value, int divisor)
        {
            if (divisor == 0)
            {
                throw new DivideByZeroException(
                    "Fix: cannot divide by zero."
                );
            }

            long raw =
                (long)value.Raw / divisor;

            return new Fix(checked((int)raw));
        }

        // =========================================
        // 6. COMPARISON
        // =========================================

        public static bool operator ==(Fix a, Fix b)
        {
            return a.Raw == b.Raw;
        }

        public static bool operator !=(Fix a, Fix b)
        {
            return a.Raw != b.Raw;
        }

        public static bool operator <(Fix a, Fix b)
        {
            return a.Raw < b.Raw;
        }

        public static bool operator >(Fix a, Fix b)
        {
            return a.Raw > b.Raw;
        }

        public static bool operator <=(Fix a, Fix b)
        {
            return a.Raw <= b.Raw;
        }

        public static bool operator >=(Fix a, Fix b)
        {
            return a.Raw >= b.Raw;
        }

        // =========================================
        // 7. MATH UTILITIES
        // =========================================

        public static Fix Abs(Fix value)
        {
            return value.Raw < 0 ? -value : value;
        }

        public static Fix Min(Fix a, Fix b)
        {
            return a.Raw <= b.Raw ? a : b;
        }

        public static Fix Max(Fix a, Fix b)
        {
            return a.Raw >= b.Raw ? a : b;
        }

        /// <summary>
        /// Giới hạn giá trị trong đoạn [min, max].
        /// </summary>
        public static Fix Clamp(
            Fix value,
            Fix min,
            Fix max)
        {
            if (min > max)
            {
                throw new ArgumentException(
                    "Fix.Clamp: min cannot exceed max."
                );
            }

            if (value < min)
                return min;

            if (value > max)
                return max;

            return value;
        }

        // =========================================
        // 8. INTEGER CONVERSION
        // =========================================

        /// <summary>
        /// Cắt phần thập phân về phía 0.
        /// -1.500 -> -1.
        /// </summary>
        public int ToIntTruncate()
        {
            return Raw / Scale;
        }

        /// <summary>
        /// Làm tròn xuống.
        /// -1.500 -> -2.
        /// </summary>
        public int ToIntFloor()
        {
            int quotient = Raw / Scale;
            int remainder = Raw % Scale;

            if (remainder < 0)
                quotient--;

            return quotient;
        }

        /// <summary>
        /// Làm tròn lên.
        /// -1.500 -> -1.
        /// </summary>
        public int ToIntCeil()
        {
            int quotient = Raw / Scale;
            int remainder = Raw % Scale;

            if (remainder > 0)
                quotient++;

            return quotient;
        }

        // =========================================
        // 9. EQUALITY AND HASH
        // =========================================

        public bool Equals(Fix other)
        {
            return Raw == other.Raw;
        }

        public override bool Equals(object obj)
        {
            return obj is Fix other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Raw;
        }

        public int CompareTo(Fix other)
        {
            return Raw.CompareTo(other.Raw);
        }

        // =========================================
        // 10. DEBUG OUTPUT
        // =========================================

        /// <summary>
        /// Hiển thị đúng 3 chữ số thập phân.
        /// Chỉ nên dùng cho debug hoặc presentation.
        /// Không gọi liên tục trong Simulation.Step().
        /// </summary>
        public override string ToString()
        {
            long magnitude = Raw;

            string sign = magnitude < 0 ? "-" : "";

            if (magnitude < 0)
                magnitude = -magnitude;

            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}{1}.{2:D3}",
                sign,
                magnitude / Scale,
                magnitude % Scale
            );
        }
    }
}
