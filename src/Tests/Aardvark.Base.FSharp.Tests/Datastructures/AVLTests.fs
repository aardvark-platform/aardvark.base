namespace Aardvark.Base.FSharp.Tests

open Aardvark.Base
open NUnit.Framework

module AVLTests =

    // Equal queries and stored entries must still be distinguishable by identity.
    type private Entry = { Key : int }

    let private check keys key =
        for descending in [false; true] do
            let context = sprintf "keys=%A, query=%d, descending=%b" keys key descending
            let order a b = if descending then compare b.Key a.Key else compare a.Key b.Key
            let mutable comparisons = 0
            let tree = AVL.custom (fun a b -> comparisons <- comparisons + 1; order a b)
            let entries = keys |> List.map (fun k -> { Key = k })
            entries |> List.iter (AVL.insert' tree)

            let query = { Key = key }
            let before = List.sortWith order entries
            let prev = before |> List.tryFindBack (fun e -> order e query < 0)
            let current = before |> List.tryFind (fun e -> order e query = 0)
            let next = before |> List.tryFind (fun e -> order e query > 0)
            let after = if current.IsSome then before else List.sortWith order (query :: before)

            comparisons <- 0
            AVL.get query tree |> ignore
            let searchCost = comparisons
            comparisons <- 0
            let mutable calls = 0
            let inserted =
                AVL.insertOrUpdateNeighbourhood tree query (fun p c n ->
                    calls <- calls + 1
                    Assert.AreEqual((prev, current, next), (p, c, n), context)
                    if current.IsSome then Assert.AreSame(current.Value, c.Value, context)
                    Assert.AreEqual(before, AVL.toList tree, context)
                )
            Assert.AreEqual(1, calls, context)
            Assert.AreEqual(searchCost, comparisons, context)
            Assert.AreEqual(current.IsNone, inserted, context)
            let actual = AVL.toList tree
            Assert.AreEqual(after, actual, context)
            List.iter2 (fun expected value -> Assert.AreSame(expected, value, context)) after actual

    let private orders =
        [ [1..15]; [15..-1..1]; [3; 1; 2]; [1; 3; 2]
          [8; 4; 12; 2; 6; 10; 14; 3; 13; 5; 11; 1; 15; 7; 9] ]

    [<Test>]
    let ``[AVL] Existing keys report their immediate neighbours without replacement`` () =
        for order in orders do
            for count in 1 .. order.Length do
                let keys = List.take count order
                for key in keys do check keys key

    [<Test>]
    let ``[AVL] Missing keys report the gap before insertion`` () =
        for order in orders do
            for index in 0 .. order.Length - 1 do
                check (List.take index order) order.[index]
