namespace Aardvark.Base.FSharp.Tests

open Aardvark.Base

open NUnit.Framework
open FsUnit
open FsCheck
open FsCheck.NUnit
open System
open System.Reflection

module MathTests =

    let equalWithin x eps = (new NUnit.Framework.Constraints.EqualConstraint(x)).Within(eps)

    [<Test>]
    let ``[Math] AverageWindow rejects non-positive window size`` () =
        let zero = Assert.Throws<ArgumentOutOfRangeException>(TestDelegate(fun () -> AverageWindow(0) |> ignore))
        let negative = Assert.Throws<ArgumentOutOfRangeException>(TestDelegate(fun () -> AverageWindow(-1) |> ignore))

        zero.ParamName |> should equal "maxCount"
        negative.ParamName |> should equal "maxCount"

    [<Test>]
    let ``[Math] AverageWindow keeps rolling average for valid window size`` () =
        let window = AverageWindow(3)

        window.Value |> should equal 0.0
        window.Count |> should equal 0

        window.Insert 3.0 |> should equal 3.0
        window.Insert 6.0 |> should equal 4.5
        window.Insert 9.0 |> should equal 6.0
        window.Insert 12.0 |> should equal 9.0

        window.Value |> should equal 9.0
        window.Count |> should equal 3

        window.Reset()
        window.Value |> should equal 0.0
        window.Count |> should equal 0
    
    let private averageWindow target capacity =
        let path = IO.Path.GetFullPath(IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "..", target, "Aardvark.Base.FSharp.dll"))
        Assert.That(IO.File.Exists path, Is.True, path)
        let assembly = Assembly.LoadFile path
        Assert.That(assembly.Location, Is.EqualTo path)
        let framework = assembly.GetCustomAttribute<Runtime.Versioning.TargetFrameworkAttribute>().FrameworkName
        Assert.That(framework, Is.EqualTo(if target = "net10.0" then ".NETCoreApp,Version=v10.0" else ".NETStandard,Version=v2.0"))
        let owner = assembly.GetType("Aardvark.Base.AverageWindow", true)
        let constructor = owner.GetConstructor [| typeof<int> |]
        let insert = owner.GetMethod("Insert", [| typeof<float> |])
        let reset = owner.GetMethod("Reset", Type.EmptyTypes)
        let value = owner.GetProperty "Value"
        let count = owner.GetProperty "Count"
        Assert.That(constructor.DeclaringType, Is.EqualTo owner)
        for method, result in [ insert, typeof<float>; reset, typeof<Void>; value.GetMethod, typeof<float>; count.GetMethod, typeof<int> ] do
            Assert.That(method.DeclaringType, Is.EqualTo owner)
            Assert.That(method.ReturnType, Is.EqualTo result)
            Assert.That(method.IsStatic, Is.False)
        let window = constructor.Invoke [| box capacity |]
        (fun v -> insert.Invoke(window, [| box v |]) |> unbox<float>),
        (fun () -> value.GetValue window |> unbox<float>),
        (fun () -> count.GetValue window |> unbox<int>),
        (fun () -> reset.Invoke(window, [||]) |> ignore)

    let private assertAverage (expected : float) (actual : float) (context : string) =
        if Double.IsNaN expected then Assert.That(Double.IsNaN actual, Is.True, context)
        elif expected = 0.0 then Assert.That(actual, Is.EqualTo 0.0, context)
        else Assert.That(BitConverter.DoubleToInt64Bits actual, Is.EqualTo(BitConverter.DoubleToInt64Bits expected), context)

    [<Test>]
    let ``[Math] AverageWindow retains small singleton replacements`` () =
        for target in [ "net10.0"; "netstandard2.0" ] do
            for magnitude in [ 1e16; 2.0 ** 53.0; 2.0 ** 100.0; 2.0 ** 500.0; Double.MaxValue ] do
                for sign in [ -1.0; 1.0 ] do
                    for small in [ 0.0; 1.0; -1.0; 0.25; -0.25; Double.Epsilon; -Double.Epsilon; 2.0 ** -1022.0; -(2.0 ** -1022.0) ] do
                        let insert, value, count, reset = averageWindow target 1
                        for cycle in 0 .. 3 do
                            let context = sprintf "%s large=%g small=%g cycle=%d" target (sign*magnitude) small cycle
                            assertAverage (sign*magnitude) (insert (sign*magnitude)) context
                            assertAverage small (insert small) context
                            assertAverage small (value()) context
                            Assert.That(count(), Is.EqualTo 1, context)
                        reset()
                        Assert.That(count(), Is.EqualTo 0)
                        assertAverage 0.0 (value()) target
                        assertAverage small (insert small) target

    [<Test>]
    let ``[Math] AverageWindow guards replacement overflow and legacy nonfinite results`` () =
        let a = 2.0 ** 1022.0
        let big = 2.0 ** 1023.0
        Assert.That(Double.IsInfinity(big - -big), Is.True, "finite subtraction must exercise overflow fallback")
        for target in [ "net10.0"; "netstandard2.0" ] do
            for sign in [ -1.0; 1.0 ] do
                let maximum = sign*Double.MaxValue
                let scripts =
                    [ 1, (List.replicate 16 [ maximum, maximum; maximum, maximum; 0.0, 0.0 ] |> List.concat)
                      2, [ sign*a, sign*a; sign*a, sign*a; sign*2.0*a, sign*1.5*a ]
                      3, [ -sign*big, -sign*big; sign*big, 0.0; sign*big, sign*big/3.0; -sign*big, sign*big/3.0 ] ]
                for capacity, script in scripts do
                    let insert, value, count, reset = averageWindow target capacity
                    for i, (input, expected) in List.indexed script do
                        let context = sprintf "%s capacity=%d sign=%g step=%d input=%g" target capacity sign i input
                        assertAverage expected (insert input) context
                        assertAverage expected (value()) context
                        Assert.That(count(), Is.EqualTo(min capacity (i+1)), context)
                    reset()
                    assertAverage 0.0 (value()) target
                    Assert.That(count(), Is.EqualTo 0)
                    assertAverage 19.0 (insert 19.0) target
            // Literal legacy model only for nonfinite compatibility, not the repair oracle.
            for capacity in [ 1; 2; 3; 7 ] do
                for script in [ [| nan; 1.0; 2.0; 0.0 |]; [| infinity; 1.0; -infinity; 0.0 |];
                                [| -infinity; 1.0; infinity; nan |]; [| 1.0; 2.0; nan; 0.0 |];
                                [| 1.0; infinity; 2.0; 0.0 |] ] @
                              (if capacity > 1 then [ [| Double.MaxValue; Double.MaxValue; 0.0; 0.0 |] ] else []) do
                    let insert, value, count, _ = averageWindow target capacity
                    let ring = Array.zeroCreate capacity
                    let mutable index = 0
                    let mutable n = 0
                    let mutable sum = 0.0
                    for i in 0 .. 31 do
                        let input = script.[i % script.Length]
                        let next =
                            if n < capacity then
                                n <- n+1
                                sum+input
                            else sum+input-ring.[index]
                        sum <- next
                        ring.[index] <- input
                        index <- (index+1) % capacity
                        let expected = sum/float n
                        let context = sprintf "%s nonfinite capacity=%d step=%d input=%g" target capacity i input
                        assertAverage expected (insert input) context
                        assertAverage expected (value()) context
                        Assert.That(count(), Is.EqualTo n, context)

    [<Test>]
    let ``[Math] AverageWindow follows queue through ring wraps and reset`` () =
        for target in [ "net10.0"; "netstandard2.0" ] do
            for capacity in [ 1; 2; 3; 7; 16; 257 ] do
                let insert, value, count, reset = averageWindow target capacity
                let queue = Collections.Generic.Queue<float>()
                let random = Random(293113)
                for phase in 0 .. 2 do
                    reset()
                    queue.Clear()
                    Assert.That(count(), Is.EqualTo 0)
                    assertAverage 0.0 (value()) target
                    for i in 0 .. 1023 do
                        // Dyadic values make every ordinary queue sum exactly represented.
                        let input = float (random.Next(-4096,4097))/8.0
                        queue.Enqueue input
                        if queue.Count > capacity then queue.Dequeue() |> ignore
                        let expected = Seq.sum queue / float queue.Count
                        let context = sprintf "%s capacity=%d phase=%d step=%d input=%g" target capacity phase i input
                        assertAverage expected (insert input) context
                        assertAverage expected (value()) context
                        Assert.That(count(), Is.EqualTo queue.Count, context)

    type RotationTestCase2D =
        {
            Src: V2d
            Dst: V2d
            Angle: float
        }
    
    module Gen =
        let floatUnit =
            gen {
            let! n = Arb.generate<uint32>
            return float n / float UInt32.MaxValue
            }
    
        let direction2d =
            gen {
                let! t = floatUnit
                return Rot2d(t * Constant.PiTimesTwo) * V2d.XAxis
            }
    
    type Generator private () =
        static member AngleTestCase =
            gen {
                let! t = Gen.floatUnit
                let angle = (t - 0.5) * Constant.PiTimesTwo
    
                let! src = Gen.direction2d
                let rot = Rot2d angle
                let dst = rot * src
    
                return { Src = src; Dst = dst; Angle = angle }
            }
            |> Arb.fromGen
    
    [<Test>]
    let ``[Math] lerp`` () =
        // Just making sure the parameter order is correct :S
        lerp 50uy 100uy 0.5                     |> should equal (Fun.Lerp(0.5, 50uy, 100uy))
        lerp 50uy 100uy 0.5f                    |> should equal (Fun.Lerp(0.5f, 50uy, 100uy))
        lerp 50y 100y 0.5                       |> should equal (Fun.Lerp(0.5, 50y, 100y))
        lerp 50y 100y 0.5f                      |> should equal (Fun.Lerp(0.5f, 50y, 100y))
        lerp 50us 100us 0.5                     |> should equal (Fun.Lerp(0.5, 50us, 100us))
        lerp 50us 100us 0.5f                    |> should equal (Fun.Lerp(0.5f, 50us, 100us))
        lerp 50s 100s 0.5                       |> should equal (Fun.Lerp(0.5, 50s, 100s))
        lerp 50s 100s 0.5f                      |> should equal (Fun.Lerp(0.5f, 50s, 100s))
        lerp 50 100 0.5                         |> should equal (Fun.Lerp(0.5, 50, 100))
        lerp 50 100 0.5f                        |> should equal (Fun.Lerp(0.5f, 50, 100))
        lerp 50u 100u 0.5                       |> should equal (Fun.Lerp(0.5, 50u, 100u))
        lerp 50u 100u 0.5f                      |> should equal (Fun.Lerp(0.5f, 50u, 100u))
        lerp 50UL 100UL 0.5                     |> should equal (Fun.Lerp(0.5, 50UL, 100UL))
        lerp 50UL 100UL 0.5f                    |> should equal (Fun.Lerp(0.5f, 50UL, 100UL))
        lerp 50L 100L 0.5                       |> should equal (Fun.Lerp(0.5, 50L, 100L))
        lerp 50L 100L 0.5f                      |> should equal (Fun.Lerp(0.5f, 50L, 100L))
        lerp 50.0 100.0 0.5                     |> should equal (Fun.Lerp(0.5, 50.0, 100.0))
        lerp 50.0f 100.0f 0.5f                  |> should equal (Fun.Lerp(0.5f, 50.0f, 100.0f))
    
        lerp (V2i(50)) (V2i(100)) 0.5           |> should equal (Fun.Lerp(0.5, V2i(50), V2i(100)))
        lerp (V2i(50)) (V2i(100)) 0.5f          |> should equal (Fun.Lerp(0.5f, V2i(50), V2i(100)))
        lerp (V2i(50)) (V2i(100)) (V2d(0.5))    |> should equal (Fun.Lerp(V2d(0.5), V2i(50), V2i(100)))
        lerp (V2i(50)) (V2i(100)) (V2f(0.5f))   |> should equal (Fun.Lerp(V2f(0.5f), V2i(50), V2i(100)))
    
        lerp (V2ui(50)) (V2ui(100)) 0.5         |> should equal (Fun.Lerp(0.5, V2ui(50), V2ui(100)))
        lerp (V2ui(50)) (V2ui(100)) 0.5f        |> should equal (Fun.Lerp(0.5f, V2ui(50), V2ui(100)))
        lerp (V2ui(50)) (V2ui(100)) (V2d(0.5))  |> should equal (Fun.Lerp(V2d(0.5), V2ui(50), V2ui(100)))
        lerp (V2ui(50)) (V2ui(100)) (V2f(0.5f)) |> should equal (Fun.Lerp(V2f(0.5f), V2ui(50), V2ui(100)))
    
        lerp (V2l(50)) (V2l(100)) 0.5           |> should equal (Fun.Lerp(0.5, V2l(50), V2l(100)))
        lerp (V2l(50)) (V2l(100)) 0.5f          |> should equal (Fun.Lerp(0.5f, V2l(50), V2l(100)))
        lerp (V2l(50)) (V2l(100)) (V2d(0.5))    |> should equal (Fun.Lerp(V2d(0.5), V2l(50), V2l(100)))
        lerp (V2l(50)) (V2l(100)) (V2f(0.5f))   |> should equal (Fun.Lerp(V2f(0.5f), V2l(50), V2l(100)))
    
        lerp (V2f(50)) (V2f(100)) 0.5f          |> should equal (Fun.Lerp(0.5f, V2f(50), V2f(100)))
        lerp (V2f(50)) (V2f(100)) (V2f(0.5f))   |> should equal (Fun.Lerp(V2f(0.5f), V2f(50), V2f(100)))
    
        lerp (V2d(50)) (V2d(100)) 0.5           |> should equal (Fun.Lerp(0.5, V2d(50), V2d(100)))
        lerp (V2d(50)) (V2d(100)) (V2d(0.5))    |> should equal (Fun.Lerp(V2d(0.5), V2d(50), V2d(100)))
    
        lerp (C4d(50.0)) (C4d(100.0)) 0.5       |> should equal (Fun.Lerp(0.5, C4d(50.0), C4d(100.0)))
    
    [<Property(Arbitrary = [| typeof<Generator> |])>]
    let ``[Math] AngleBetween 2D`` (input: RotationTestCase2D) =
        let result = Vec.AngleBetween(input.Src, input.Dst)
        result |> should be (equalWithin (abs input.Angle) 0.00001)
    
    [<Property(Arbitrary = [| typeof<Generator> |])>]
    let ``[Math] AngleBetweenFast 2D`` (input: RotationTestCase2D) =
        let result = Vec.AngleBetweenFast(input.Src, input.Dst)
        result |> should be (equalWithin (abs input.Angle) 0.00001)
    
    [<Property(Arbitrary = [| typeof<Generator> |])>]
    let ``[Math] AngleBetweenSigned 2D`` (input: RotationTestCase2D) =
        let result = Vec.AngleBetweenSigned(input.Src, input.Dst)
        result |> should be (equalWithin input.Angle 0.00001)

    let inline isPowerOfTwo (value: 'T) =
        let rec check i =
            if i > 63 then false
            else
                if uint64 value = (1UL <<< i) then true
                else check (i + 1)
        check 0

    let arb32 = Arb.Default.DoNotSizeInt32()
    let arb32u = Arb.Default.DoNotSizeUInt32()
    let arb64 = Arb.Default.DoNotSizeInt64()
    let arb64u = Arb.Default.DoNotSizeUInt64()

    [<Property>]
    let ``[Math] IsPowerOfTwo (int32)`` () =
        Prop.forAll arb32 (fun (DoNotSize value) ->
            let result = value.IsPowerOfTwo()
            let expected = value = 0 || (value > 0 && isPowerOfTwo value)
            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] IsPowerOfTwo (uint32)`` () =
        Prop.forAll arb32u (fun (DoNotSize value) ->
            let result = value.IsPowerOfTwo()
            let expected = value = 0u || isPowerOfTwo value
            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] IsPowerOfTwo (int64)`` () =
        Prop.forAll arb64 (fun (DoNotSize value) ->
            let result = value.IsPowerOfTwo()
            let expected = value = 0L || (value > 0L && isPowerOfTwo value)
            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] IsPowerOfTwo (uint64)`` () =
        Prop.forAll arb64u (fun (DoNotSize value) ->
            let result = value.IsPowerOfTwo()
            let expected = value = 0UL || isPowerOfTwo value
            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] NextPowerOfTwo (int32)`` () =
        Prop.forAll arb32 (fun (DoNotSize value) ->
            let result = value.NextPowerOfTwo()
            let expected =
                if value <= 0 then 0
                elif value > (1 <<< 30) then Int32.MinValue
                elif isPowerOfTwo value then value
                else 1 <<< (Fun.Log2Int(value) + 1)

            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] NextPowerOfTwo (uint32)`` () =
        Prop.forAll arb32u (fun (DoNotSize value) ->
            let result = value.NextPowerOfTwo()
            let expected =
                if value = 0u || value > (1u <<< 31) then 0u
                elif isPowerOfTwo value then value
                else 1u <<< (Fun.Log2Int(value) + 1)

            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] NextPowerOfTwo (int64)`` () =
        Prop.forAll arb64 (fun (DoNotSize value) ->
            let result = value.NextPowerOfTwo()
            let expected =
                if value <= 0L then 0L
                elif value > (1L <<< 62) then Int64.MinValue
                elif isPowerOfTwo value then value
                else 1L <<< (Fun.Log2Int(value) + 1)

            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] NextPowerOfTwo (uint64)`` () =
        Prop.forAll arb64u (fun (DoNotSize value) ->
            let result = value.NextPowerOfTwo()
            let expected =
                if value = 0UL || value > (1UL <<< 63) then 0UL
                elif isPowerOfTwo value then value
                else 1UL <<< (Fun.Log2Int(value) + 1)

            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] PrevPowerOfTwo (int32)`` () =
        Prop.forAll arb32 (fun (DoNotSize value) ->
            let result = value.PrevPowerOfTwo()
            let expected =
                if value <= 0 then 0
                elif isPowerOfTwo value then value
                else 1 <<< Fun.Log2Int(value)

            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] PrevPowerOfTwo (uint32)`` () =
        Prop.forAll arb32u (fun (DoNotSize value) ->
            let result = value.PrevPowerOfTwo()
            let expected =
                if value = 0u then 0u
                elif isPowerOfTwo value then value
                else 1u <<< Fun.Log2Int(value)

            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] PrevPowerOfTwo (int64)`` () =
        Prop.forAll arb64 (fun (DoNotSize value) ->
            let result = value.PrevPowerOfTwo()
            let expected =
                if value <= 0L then 0L
                elif isPowerOfTwo value then value
                else 1L <<< Fun.Log2Int(value)

            result |> should be (equal expected)
        )

    [<Property>]
    let ``[Math] PrevPowerOfTwo (uint64)`` () =
        Prop.forAll arb64u (fun (DoNotSize value) ->
            let result = value.PrevPowerOfTwo()
            let expected =
                if value = 0UL then 0UL
                elif isPowerOfTwo value then value
                else 1UL <<< Fun.Log2Int(value)

            result |> should be (equal expected)
        )
