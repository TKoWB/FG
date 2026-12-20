
using System;
using NUnit.Framework;
using FG.Sim;

namespace FG.Sim.Tests
{
    public class FixTests
    {
        // =========================================
        // 01. CONSTANTS
        // =========================================

        [Test]
        public void ConstantsAndDefault_AreCorrect()
        {
            Assert.AreEqual(1000, Fix.Scale);

            Assert.AreEqual(0, Fix.Zero.Raw);
            Assert.AreEqual(1000, Fix.One.Raw);
            Assert.AreEqual(500, Fix.Half.Raw);
            Assert.AreEqual(1, Fix.Epsilon.Raw);

            Assert.AreEqual(0, default(Fix).Raw);

            Assert.AreEqual(
                int.MinValue,
                Fix.MinValue.Raw
            );

            Assert.AreEqual(
                int.MaxValue,
                Fix.MaxValue.Raw
            );
        }

        // =========================================
        // 02. CONSTRUCTION
        // =========================================

        [Test]
        public void Construction_ProducesCorrectRawValues()
        {
            Assert.AreEqual(1250, Fix.FromRaw(1250).Raw);
            Assert.AreEqual(5000, Fix.FromInt(5).Raw);
            Assert.AreEqual(-2000, Fix.FromInt(-2).Raw);
            Assert.AreEqual(1000, new Fix(1000).Raw);
        }

        // =========================================
        // 03. RATIO
        // =========================================

        [Test]
        public void FromRatio_ProducesCorrectValues()
        {
            Assert.AreEqual(
                1500,
                Fix.FromRatio(3, 2).Raw
            );

            Assert.AreEqual(
                333,
                Fix.FromRatio(1, 3).Raw
            );

            Assert.AreEqual(
                -333,
                Fix.FromRatio(-1, 3).Raw
            );

            Assert.AreEqual(
                -333,
                Fix.FromRatio(1, -3).Raw
            );

            Assert.AreEqual(
                333,
                Fix.FromRatio(-1, -3).Raw
            );
        }

        // =========================================
        // 04. ADDITION AND SUBTRACTION
        // =========================================

        [Test]
        public void AddAndSubtract_AreCorrect()
        {
            Fix a = Fix.FromRaw(1500);
            Fix b = Fix.FromRaw(750);

            Assert.AreEqual(2250, (a + b).Raw);
            Assert.AreEqual(750, (a - b).Raw);
            Assert.AreEqual(-750, (b - a).Raw);
            Assert.AreEqual(-1500, (-a).Raw);

            Assert.AreEqual(
                300,
                (Fix.FromRaw(100) + Fix.FromRaw(200)).Raw
            );
        }

        // =========================================
        // 05. MULTIPLICATION
        // =========================================

        [Test]
        public void Multiplication_UsesCorrectScale()
        {
            Fix a = Fix.FromRaw(1500);
            Fix b = Fix.FromRaw(2500);

            Assert.AreEqual(3750, (a * b).Raw);
            Assert.AreEqual(-3750, (-a * b).Raw);

            Assert.AreEqual(3750, Fix.Mul(a, b).Raw);

            Assert.AreEqual(
                0,
                (a * Fix.Zero).Raw
            );

            Assert.AreEqual(
                a.Raw,
                (a * Fix.One).Raw
            );
        }

        // =========================================
        // 06. ROUNDING RULE
        // =========================================

        [Test]
        public void Multiplication_TruncatesTowardZero()
        {
            Fix a = Fix.FromRaw(333);
            Fix b = Fix.FromRaw(333);

            // 0.333 * 0.333 = 0.110889.
            // Fixed-point result = 0.110.

            Assert.AreEqual(110, (a * b).Raw);
            Assert.AreEqual(-110, (-a * b).Raw);

            Assert.AreEqual(
                0,
                (Fix.Epsilon * Fix.Epsilon).Raw
            );
        }

        // =========================================
        // 07. DIVISION
        // =========================================

        [Test]
        public void Division_UsesCorrectScale()
        {
            Fix a = Fix.FromRaw(1500);
            Fix b = Fix.FromInt(2);

            Assert.AreEqual(750, (a / b).Raw);

            Assert.AreEqual(
                333,
                (Fix.One / Fix.FromInt(3)).Raw
            );

            Assert.AreEqual(
                -333,
                (-Fix.One / Fix.FromInt(3)).Raw
            );

            Assert.AreEqual(
                a.Raw,
                (a / Fix.One).Raw
            );
        }

        // =========================================
        // 08. INTEGER OPERATORS
        // =========================================

        [Test]
        public void IntegerOperators_AreCorrect()
        {
            Fix value = Fix.FromRaw(1250);

            Assert.AreEqual(3750, (value * 3).Raw);
            Assert.AreEqual(3750, (3 * value).Raw);

            Assert.AreEqual(625, (value / 2).Raw);

            Assert.AreEqual(
                -625,
                (value / -2).Raw
            );
        }

        // =========================================
        // 09. INTEGER CONVERSION
        // =========================================

        [Test]
        public void IntegerConversion_HandlesNegativeValues()
        {
            Fix positive = Fix.FromRaw(1500);
            Fix negative = Fix.FromRaw(-1500);

            Assert.AreEqual(1, positive.ToIntTruncate());
            Assert.AreEqual(1, positive.ToIntFloor());
            Assert.AreEqual(2, positive.ToIntCeil());

            Assert.AreEqual(-1, negative.ToIntTruncate());
            Assert.AreEqual(-2, negative.ToIntFloor());
            Assert.AreEqual(-1, negative.ToIntCeil());

            Assert.AreEqual(
                -1,
                Fix.FromRaw(-1).ToIntFloor()
            );

            Assert.AreEqual(
                0,
                Fix.FromRaw(-1).ToIntCeil()
            );

            Assert.AreEqual(
                -2,
                Fix.FromInt(-2).ToIntFloor()
            );
        }

        // =========================================
        // 10. EXTREME INTEGER VALUES
        // =========================================

        [Test]
        public void IntegerConversion_HandlesExtremeValues()
        {
            Assert.AreEqual(
                -2147484,
                Fix.MinValue.ToIntFloor()
            );

            Assert.AreEqual(
                -2147483,
                Fix.MinValue.ToIntCeil()
            );

            Assert.AreEqual(
                2147483,
                Fix.MaxValue.ToIntFloor()
            );

            Assert.AreEqual(
                2147484,
                Fix.MaxValue.ToIntCeil()
            );
        }

        // =========================================
        // 11. COMPARISON
        // =========================================

        [Test]
        public void Comparisons_AreCorrect()
        {
            Fix a = Fix.FromInt(2);
            Fix b = Fix.FromInt(3);
            Fix c = Fix.FromRaw(2000);

            Assert.IsTrue(a < b);
            Assert.IsTrue(b > a);

            Assert.IsTrue(a <= c);
            Assert.IsTrue(a >= c);

            Assert.IsTrue(a == c);
            Assert.IsTrue(a != b);

            Assert.IsTrue(a.CompareTo(b) < 0);
            Assert.IsTrue(b.CompareTo(a) > 0);
            Assert.AreEqual(0, a.CompareTo(c));
        }

        // =========================================
        // 12. MATH UTILITIES
        // =========================================

        [Test]
        public void MathUtilities_AreCorrect()
        {
            Fix min = Fix.FromInt(-2);
            Fix max = Fix.FromInt(2);

            Assert.AreEqual(
                2000,
                Fix.Abs(min).Raw
            );

            Assert.AreEqual(
                -2000,
                Fix.Min(min, max).Raw
            );

            Assert.AreEqual(
                2000,
                Fix.Max(min, max).Raw
            );

            Assert.AreEqual(
                -2000,
                Fix.Clamp(Fix.FromInt(-5), min, max).Raw
            );

            Assert.AreEqual(
                2000,
                Fix.Clamp(Fix.FromInt(5), min, max).Raw
            );

            Assert.AreEqual(
                1000,
                Fix.Clamp(Fix.One, min, max).Raw
            );

            Assert.Throws<ArgumentException>(() =>
            {
                _ = Fix.Clamp(Fix.Zero, max, min);
            });
        }

        // =========================================
        // 13. EQUALITY AND HASH
        // =========================================

        [Test]
        public void EqualityAndHashCode_AreConsistent()
        {
            Fix a = Fix.FromInt(1);
            Fix b = Fix.FromRaw(1000);

            Assert.IsTrue(a.Equals(b));
            Assert.IsTrue(a.Equals((object)b));

            Assert.IsFalse(a.Equals(null));
            Assert.IsFalse(a.Equals((object)1000));

            Assert.AreEqual(
                a.GetHashCode(),
                b.GetHashCode()
            );
        }

        // =========================================
        // 14. DEBUG STRING
        // =========================================

        [Test]
        public void ToString_FormatsCorrectly()
        {
            Assert.AreEqual(
                "1.250",
                Fix.FromRaw(1250).ToString()
            );

            Assert.AreEqual(
                "-0.001",
                Fix.FromRaw(-1).ToString()
            );

            Assert.AreEqual(
                "0.000",
                Fix.Zero.ToString()
            );

            Assert.AreEqual(
                "-2147483.648",
                Fix.MinValue.ToString()
            );
        }

        // =========================================
        // 15. DIVISION BY ZERO
        // =========================================

        [Test]
        public void DivideByZero_ThrowsException()
        {
            Assert.Throws<DivideByZeroException>(() =>
            {
                _ = Fix.One / Fix.Zero;
            });

            Assert.Throws<DivideByZeroException>(() =>
            {
                _ = Fix.One / 0;
            });

            Assert.Throws<DivideByZeroException>(() =>
            {
                _ = Fix.FromRatio(1, 0);
            });
        }

        // =========================================
        // 16. OVERFLOW PROTECTION
        // =========================================

        [Test]
        public void Overflow_IsHandledExplicitly()
        {
            // Trung gian vượt int nhưng kết quả hợp lệ.
            Fix large = Fix.FromInt(1500000);

            Assert.AreEqual(
                large.Raw,
                (large * Fix.One).Raw
            );

            Assert.AreEqual(
                large.Raw,
                (large / Fix.One).Raw
            );

            // Kết quả cuối vượt phạm vi int.
            Assert.Throws<OverflowException>(() =>
            {
                _ = Fix.MaxValue + Fix.Epsilon;
            });

            Assert.Throws<OverflowException>(() =>
            {
                _ = Fix.MinValue - Fix.Epsilon;
            });

            Assert.Throws<OverflowException>(() =>
            {
                _ = Fix.MaxValue * Fix.FromInt(2);
            });

            Assert.Throws<OverflowException>(() =>
            {
                _ = Fix.FromInt(int.MaxValue);
            });

            Assert.Throws<OverflowException>(() =>
            {
                _ = Fix.Abs(Fix.MinValue);
            });

            Assert.Throws<OverflowException>(() =>
            {
                _ = Fix.MinValue / -1;
            });

            Assert.Throws<OverflowException>(() =>
            {
                _ = Fix.MaxValue / Fix.Epsilon;
            });
        }

        // =========================================
        // 17. REPEATED TICK CALCULATION
        // =========================================

        [Test]
        public void RepeatedTickCalculation_IsConsistent()
        {
            Fix velocity = Fix.FromRaw(75);

            Fix positionA = Fix.Zero;
            Fix positionB = Fix.Zero;

            for (int tick = 0; tick < 600; tick++)
            {
                positionA += velocity;
            }

            for (int tick = 0; tick < 600; tick++)
            {
                positionB += velocity;
            }

            Assert.AreEqual(
                positionA.Raw,
                positionB.Raw
            );

            Assert.AreEqual(
                45000,
                positionA.Raw
            );

            Assert.AreEqual(
                Fix.FromInt(45),
                positionA
            );
        }
    }
}
