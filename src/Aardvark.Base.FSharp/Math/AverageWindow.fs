namespace Aardvark.Base

open System

/// Represents a moving average window of a sequence.
/// It builds the average of the last N inserted values.
type AverageWindow(maxCount : int) =
    do
        if maxCount <= 0 then
            raise <| ArgumentOutOfRangeException("maxCount")

    let values = Array.zeroCreate maxCount
    let mutable index = 0
    let mutable count = 0
    let mutable sum = 0.0

    /// Insert a new value to the sequence and returns the average of the last N values.
    member x.Insert(v : float) =
        let newSum =
            if count < maxCount then
                count <- count + 1
                sum + v
            else
                let outgoing = values.[index]
                let remaining = sum - outgoing
                // Keep the original order for subtraction overflow and nonfinite sums.
                if Double.IsInfinity remaining || Double.IsNaN remaining then
                    sum + v - outgoing
                else
                    remaining + v

        sum <- newSum
        values.[index] <- v
        index <- (index + 1) % maxCount

        x.Value

    /// The number of currently inserted values.
    member x.Count = count

    /// Returns the average of the last N inserted values.
    member x.Value =
        if count = 0 then 0.0
        else sum / float count

    /// Resets the average window.
    member x.Reset() =
        index <- 0
        count <- 0
        sum <- 0.0
