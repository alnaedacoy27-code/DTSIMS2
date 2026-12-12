Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Globalization

''' <summary>
''' The arithmetic and wording of purchase orders and of checking a delivery against one.
''' No database here, so every rule can be tested (DTSIMS2.Tests/PurchaseOrderMathTests.vb).
''' </summary>
Public Module PurchaseOrderMath

    ' the stored status of an order ...
    Public Const Draft As String = "draft"
    Public Const Sent As String = "sent"
    Public Const Closed As String = "closed"
    Public Const Cancelled As String = "cancelled"
    ' ... and the two it can show while it is "sent"
    Public Const PartReceived As String = "partial"
    Public Const Received As String = "received"

    ''' <summary>The good quantity of a delivery line: what arrived minus what goes back to the supplier.</summary>
    Public Function Good(arrived As Decimal, over As Decimal, damaged As Decimal, wrong As Decimal) As Decimal
        Return arrived - over - damaged - wrong
    End Function

    ''' <summary>Extra quantity on an order delivery, calculated from what arrived and was still owed.</summary>
    Public Function Over(arrived As Decimal, owed As Decimal, onOrder As Boolean) As Decimal
        If Not onOrder Then Return 0D
        Return Math.Max(0D, arrived - Math.Max(0D, owed))
    End Function

    ''' <summary>"" when the checked quantities make sense for the unit; otherwise what is wrong.</summary>
    Public Function CheckProblem(arrived As Decimal, over As Decimal, damaged As Decimal, wrong As Decimal, unit As Object) As String
        Dim p As String = Units.Problem(arrived, unit)
        If p.Length > 0 Then Return "Arrived: " & p
        For Each pair As KeyValuePair(Of String, Decimal) In New KeyValuePair(Of String, Decimal)() {
                New KeyValuePair(Of String, Decimal)("Over", over),
                New KeyValuePair(Of String, Decimal)("Damaged", damaged),
                New KeyValuePair(Of String, Decimal)("Wrong item", wrong)}
            If pair.Value < 0D Then Return pair.Key & ": cannot be below 0."
            If pair.Value > 0D Then
                p = Units.Problem(pair.Value, unit)
                If p.Length > 0 Then Return pair.Key & ": " & p
            End If
        Next
        If over + damaged + wrong > arrived Then
            Return "Over, damaged and wrong items together (" & Units.Format(over + damaged + wrong, unit) &
                   ") cannot be more than what arrived (" & Units.Format(arrived, unit) & ")."
        End If
        Return ""
    End Function

    ''' <summary>
    ''' The cost a new order line is locked to (per piece / kilo): what this supplier charged the last time it delivered
    ''' the item, otherwise the item's current cost (from any supplier, or the stock recorded when the system started).
    ''' -1 when the item has never had a cost: then its first cost is typed from the supplier's quote.
    ''' </summary>
    Public Function ReferenceCost(lastSupplierCost As Decimal?, currentCost As Decimal) As Decimal
        If lastSupplierCost.HasValue AndAlso lastSupplierCost.Value >= 0D Then Return lastSupplierCost.Value
        If currentCost > 0D Then Return currentCost
        Return -1D
    End Function

    ''' <summary>The cost of one piece / kilo. byPack: enteredCost is the cost of one pack of packSize.</summary>
    Public Function UnitCost(byPack As Boolean, enteredCost As Decimal, packSize As Decimal) As Decimal
        If Not byPack OrElse packSize <= 0D Then Return enteredCost
        Return Math.Round(enteredCost / packSize, 4, MidpointRounding.AwayFromZero)
    End Function

    ''' <summary>The cost of a line of qty pieces / kilos, to the centavo. A pack line need not be whole packs.</summary>
    Public Function LineCost(qty As Decimal, byPack As Boolean, enteredCost As Decimal, packSize As Decimal) As Decimal
        If byPack AndAlso packSize > 0D Then Return Math.Round(qty * enteredCost / packSize, 2, MidpointRounding.AwayFromZero)
        Return Math.Round(qty * enteredCost, 2, MidpointRounding.AwayFromZero)
    End Function

    ''' <summary>What the supplier still has to send for an order line (never below 0).</summary>
    Public Function Owed(ordered As Decimal, received As Decimal, writtenOff As Decimal) As Decimal
        Return Math.Max(0D, ordered - received - writtenOff)
    End Function

    ''' <summary>
    ''' What an order shows: draft / closed / cancelled as stored; a sent order is "received" once nothing is owed
    ''' on any line, "partial" once something arrived, otherwise "sent".
    ''' </summary>
    Public Function State(status As String, lineCount As Integer, linesDone As Integer, anyReceived As Boolean) As String
        Select Case If(status, "")
            Case Sent
                If lineCount > 0 AndAlso linesDone >= lineCount Then Return Received
                If anyReceived Then Return PartReceived
                Return Sent
            Case Draft, Closed, Cancelled
                Return status
            Case Else
                Return Draft
        End Select
    End Function

    Public Function StateText(state As String) As String
        Select Case state
            Case Draft : Return "Draft"
            Case Sent : Return "Sent"
            Case PartReceived : Return "Partly received"
            Case Received : Return "Received"
            Case Closed : Return "Closed"
            Case Cancelled : Return "Cancelled"
            Case Else : Return state
        End Select
    End Function

    ''' <summary>Still waiting for items: sent or partly received.</summary>
    Public Function IsOpenForReceiving(state As String) As Boolean
        Return state = Sent OrElse state = PartReceived
    End Function

    ''' <summary>"4 packs of 10 pcs", "100 pcs", "25 kg": how a line was ordered.</summary>
    Public Function OrderedText(qty As Decimal, unit As Object, byPack As Boolean, packSize As Decimal) As String
        If byPack AndAlso packSize > 0D Then
            Dim packs As Decimal = qty / packSize
            If packs = Math.Truncate(packs) Then
                Return Units.Number(packs) & If(packs = 1D, " pack of ", " packs of ") & Units.Format(packSize, unit)
            End If
        End If
        Return Units.Format(qty, unit)
    End Function

    ''' <summary>The short note shown beside a checked delivery line, e.g. "6 over, goes back" or "8 kg short, still owed".</summary>
    Public Function CheckNote(owedBefore As Decimal, arrived As Decimal, over As Decimal, damaged As Decimal, wrong As Decimal,
                              orderedUnitCost As Decimal, invoiceUnitCost As Decimal, unit As Object) As String
        Dim parts As New List(Of String)()
        If over > 0D Then parts.Add(Units.Format(over, unit) & " over, goes back")
        If damaged > 0D Then parts.Add(Units.Format(damaged, unit) & " damaged, goes back")
        If wrong > 0D Then parts.Add(Units.Format(wrong, unit) & " wrong item, goes back")
        Dim good As Decimal = PurchaseOrderMath.Good(arrived, over, damaged, wrong)
        ' damaged and wrong items are still owed: the supplier has to send good ones
        If good < owedBefore Then
            parts.Add(Units.Format(owedBefore - good, unit) & " still owed")
        ElseIf good > owedBefore Then
            parts.Add(Units.Format(good - owedBefore, unit) & " more than owed")
        End If
        Dim diff As Decimal = invoiceUnitCost - orderedUnitCost
        If Math.Abs(diff) >= 0.00005D Then
            parts.Add("cost " & If(diff > 0D, "+", "-") & Currency.FormatCost(Math.Abs(diff)) & " " & Units.Per(unit))
        End If
        If parts.Count = 0 Then Return "Matches the order"
        Return String.Join(", ", parts)
    End Function

    ''' <summary>
    ''' The text message to the supplier (at most maxLength characters, the size of one queued SMS):
    ''' "DARWIN TRADING order PO-2026-0007: 100 pcs Deformed bar 10mm; 25 kg Nails 2in. Please deliver by Dec 12. Thank you."
    ''' Lines that do not fit become "+3 more items (see the printed order)".
    ''' </summary>
    Public Function SmsText(shopName As String, poNo As String, lines As IList(Of String), expected As Date?, maxLength As Integer) As String
        Dim head As String = If(String.IsNullOrWhiteSpace(shopName), "DARWIN TRADING", shopName.Trim()) & " order " & poNo & ": "
        Dim tail As String = If(expected.HasValue,
                                " Please deliver by " & expected.Value.ToString("MMM d", CultureInfo.InvariantCulture) & ". Thank you.",
                                " Thank you.")
        Dim taken As New List(Of String)()
        For i As Integer = 0 To lines.Count - 1
            Dim candidate As New List(Of String)(taken)
            candidate.Add(lines(i))
            If Compose(head, candidate, lines.Count - candidate.Count, tail).Length > maxLength Then Exit For
            taken = candidate
        Next
        Dim text As String = Compose(head, taken, lines.Count - taken.Count, tail)
        Return If(text.Length <= maxLength, text, text.Substring(0, maxLength))
    End Function

    Private Function Compose(head As String, taken As List(Of String), left As Integer, tail As String) As String
        Dim n As String = left.ToString(CultureInfo.InvariantCulture)
        If left = 0 Then Return head & String.Join("; ", taken) & "." & tail
        If taken.Count = 0 Then Return head & n & If(left = 1, " item", " items") & " (see the printed order)." & tail
        Return head & String.Join("; ", taken) & "; +" & n & If(left = 1, " more item", " more items") & " (see the printed order)." & tail
    End Function

End Module
