Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Data
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>A purchase order from start to end against the sandbox database (the example in the mockup).</summary>
<TestClass>
Public Class PurchaseOrderFlowTests

    Private Const Supplier As Integer = 1
    Private Const User As Integer = 1

    <ClassInitialize>
    Public Shared Sub Connect(ctx As TestContext)
        Dim s As New ConnectionSettings()
        s.Server = "127.0.0.1"
        s.Port = 3306
        s.Database = "dtsims2_db"
        s.User = "dtsims_sandbox"
        s.Password = "sandbox-only"
        Db.Configure(s)
        Dim msg As String = ""
        Assert.AreEqual(DbStatus.Ok, Db.CheckStatus(msg), msg)
    End Sub

    Private Shared Function Stock(productId As Integer) As Decimal
        Return Convert.ToDecimal(Db.Scalar("SELECT qty_on_hand FROM products WHERE id = @p", Db.Params("@p", productId)))
    End Function

    Private Shared Function NewSentOrder(lines As (Product As Integer, Qty As Decimal, Mode As String, Pack As Decimal, Cost As Decimal)()) As Integer
        Dim id As Integer
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.Create(Supplier, Date.Today, Date.Today.AddDays(3), "test", User, id))
        For Each l In lines
            Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.SaveLine(id, l.Product, l.Qty, l.Mode, l.Pack, l.Cost, True))
        Next
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.MarkSent(id, "text", User))
        Return id
    End Function

    Private Shared Function Line(items As DataTable, productId As Integer) As DataRow
        For Each r As DataRow In items.Rows
            If Convert.ToInt32(r("product_id")) = productId Then Return r
        Next
        Assert.Fail("no line for product " & productId.ToString())
        Return Nothing
    End Function

    Private Shared Function Owed(poId As Integer, productId As Integer) As Decimal
        Return Convert.ToDecimal(Line(PurchaseOrderRepository.GetLines(poId), productId)("owed"))
    End Function

    Private Shared Function Returns(batchId As Integer) As DataTable
        Return Db.Table("SELECT id, product_id, reason, qty, status FROM supplier_returns WHERE delivery_id = @b ORDER BY id", Db.Params("@b", batchId))
    End Function

    <TestMethod>
    Public Sub WholeOrder_FromOrderingToReceived()
        ' 100 bars, 50 bars, 20 kg rods, 4 packs of 10 sheets, 200 tubes
        Dim po As Integer = NewSentOrder({(1, 100D, "piece", 1D, 78D), (2, 50D, "piece", 1D, 112D), (5, 20D, "piece", 1D, 85D),
                                          (3, 4D, "pack", 10D, 3600D), (4, 200D, "piece", 1D, 1.25D)})
        Dim order As DataRow = PurchaseOrderRepository.GetOrder(po)
        Assert.AreEqual("sent", order("state").ToString())
        Assert.AreEqual(7800D + 5600D + 1700D + 14400D + 250D, Convert.ToDecimal(order("total_cost")))
        Assert.AreEqual(40D, Owed(po, 3))

        ' a sent order is locked
        Assert.AreEqual(OrderResult.WrongStatus, PurchaseOrderRepository.SaveLine(po, 6, 1D, "piece", 1D, 10D, True))

        Dim batch As Integer
        Dim busy As String = ""
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CreateBatchFromOrder(po, Date.Today, User, batch, busy))
        Assert.AreEqual("checking", DeliveryRepository.GetBatch(batch)("status").ToString())
        Dim items As DataTable = DeliveryRepository.GetItems(batch)
        Assert.AreEqual(5, items.Rows.Count)
        Assert.AreEqual(40D, Convert.ToDecimal(Line(items, 3)("qty")))
        Assert.AreEqual(14400D, Convert.ToDecimal(Line(items, 3)("line_cost")))

        ' only one delivery of an order can be checked at a time
        Dim other As Integer
        Assert.AreEqual(BatchResult.AlreadyChecking, DeliveryRepository.CreateBatchFromOrder(po, Date.Today, User, other, busy))
        Assert.AreEqual(DeliveryRepository.GetBatch(batch)("batch_no").ToString(), busy)

        ' an order line is checked, not added again
        Assert.AreEqual(BatchResult.OnOrder, DeliveryRepository.SaveItem(batch, 1, 5D, "piece", 1D, 78D, 230D, True))

        Dim price As Func(Of Integer, Decimal) = Function(p) Convert.ToDecimal(Line(items, p)("selling_price"))
        ' 56 bars came, 6 too many
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CheckLine(batch, CInt(Line(items, 2)("id")), 56D, 6D, 0D, 0D, 112D, price(2), False))
        ' only 12 kg rods
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CheckLine(batch, CInt(Line(items, 5)("id")), 12D, 0D, 0D, 0D, 85D, price(5), False))
        ' 3 sheets damaged (cost still per pack)
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CheckLine(batch, CInt(Line(items, 3)("id")), 40D, 0D, 3D, 0D, 3600D, price(3), False))
        ' 100 wrong tubes
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CheckLine(batch, CInt(Line(items, 4)("id")), 200D, 0D, 0D, 100D, 1.25D, price(4), False))
        ' a different invoice cost needs a confirmation
        Assert.AreEqual(BatchResult.PriceLocked, DeliveryRepository.CheckLine(batch, CInt(Line(items, 1)("id")), 100D, 0D, 0D, 0D, 80D, price(1), False))
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CheckLine(batch, CInt(Line(items, 1)("id")), 100D, 0D, 0D, 0D, 80D, price(1), True))
        ' more back than arrived is refused
        Assert.AreEqual(BatchResult.Invalid, DeliveryRepository.CheckLine(batch, CInt(Line(items, 1)("id")), 10D, 6D, 5D, 0D, 80D, price(1), True))

        Dim before As New Dictionary(Of Integer, Decimal)
        For Each p As Integer In {1, 2, 3, 4, 5}
            before(p) = Stock(p)
        Next
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.SendToInventory(batch, User))
        Assert.AreEqual("sent", DeliveryRepository.GetBatch(batch)("status").ToString())
        ' stock goes up by the good items only
        Assert.AreEqual(before(1) + 100D, Stock(1))
        Assert.AreEqual(before(2) + 50D, Stock(2))
        Assert.AreEqual(before(5) + 12D, Stock(5))
        Assert.AreEqual(before(3) + 37D, Stock(3))
        Assert.AreEqual(before(4) + 100D, Stock(4))
        Assert.AreEqual(80D, Convert.ToDecimal(Db.Scalar("SELECT cost_price FROM products WHERE id = 1")))

        ' and the stock history adds up: in, then out to the supplier
        Dim moved As Decimal = Convert.ToDecimal(Db.Scalar(
            "SELECT SUM(qty_change) FROM inventory_movements WHERE product_id = 3 AND ((reference_type = 'delivery' AND reference_id = @b) OR " &
            "(reference_type = 'supplier_return' AND reference_id IN (SELECT id FROM supplier_returns WHERE delivery_id = @b)))", Db.Params("@b", batch)))
        Assert.AreEqual(37D, moved)

        Dim rt As DataTable = Returns(batch)
        Assert.AreEqual(3, rt.Rows.Count)
        Assert.AreEqual("over", rt.Rows(0)("reason").ToString())
        Assert.AreEqual(6D, Convert.ToDecimal(rt.Rows(0)("qty")))
        Assert.AreEqual("damaged", rt.Rows(1)("reason").ToString())
        Assert.AreEqual("wrong_item", rt.Rows(2)("reason").ToString())
        Assert.AreEqual(37D, Convert.ToDecimal(Line(DeliveryRepository.GetItems(batch), 3)("qty_remaining")))

        ' what is still owed: 8 kg rods, 3 sheets (damaged), 100 tubes (wrong)
        Assert.AreEqual(0D, Owed(po, 1))
        Assert.AreEqual(0D, Owed(po, 2))
        Assert.AreEqual(8D, Owed(po, 5))
        Assert.AreEqual(3D, Owed(po, 3))
        Assert.AreEqual(100D, Owed(po, 4))
        Assert.AreEqual("partial", PurchaseOrderRepository.GetOrder(po)("state").ToString())

        ' the supplier replaces the sheets, refunds the tubes and takes the over bars back
        Dim sheets As Decimal = Stock(3)
        Dim bars As Decimal = Stock(2)
        Assert.AreEqual(ReturnResult.Ok, SupplierReturnRepository.Settle({CInt(rt.Rows(1)("id"))}, "replaced", 0D, "", User))
        Assert.AreEqual(ReturnResult.Ok, SupplierReturnRepository.Settle({CInt(rt.Rows(2)("id"))}, "refunded", 125D, "", User))
        Assert.AreEqual(ReturnResult.Ok, SupplierReturnRepository.Settle({CInt(rt.Rows(0)("id"))}, "taken_back", 0D, "", User))
        Assert.AreEqual(sheets + 3D, Stock(3))
        Assert.AreEqual(bars, Stock(2))
        Assert.AreEqual(0D, Owed(po, 3))
        Assert.AreEqual(0D, Owed(po, 4))
        Assert.AreEqual("Taken back", SupplierReturnRepository.StatusText(Returns(batch).Rows(0)("status")))

        ' an order with something owed cannot be cancelled, only closed
        Assert.AreEqual(OrderResult.HasDeliveries, PurchaseOrderRepository.Cancel(po, User))

        ' the last 8 kg arrive in a second delivery: only that line is loaded
        Dim batch2 As Integer
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CreateBatchFromOrder(po, Date.Today, User, batch2, busy))
        Dim items2 As DataTable = DeliveryRepository.GetItems(batch2)
        Assert.AreEqual(1, items2.Rows.Count)
        Assert.AreEqual(8D, Convert.ToDecimal(items2.Rows(0)("qty")))
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.SendToInventory(batch2, User))
        Assert.AreEqual("received", PurchaseOrderRepository.GetOrder(po)("state").ToString())

        ' nothing left to deliver
        Dim batch3 As Integer
        Assert.AreEqual(BatchResult.Empty, DeliveryRepository.CreateBatchFromOrder(po, Date.Today, User, batch3, busy))
    End Sub

    <TestMethod>
    Public Sub ClosedOrder_CannotBeReceived()
        Dim po As Integer = NewSentOrder({(1, 10D, "piece", 1D, 78D)})
        Dim batch As Integer
        Dim busy As String = ""
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CreateBatchFromOrder(po, Date.Today, User, batch, busy))
        ' a delivery being checked keeps the order open
        Assert.AreEqual(OrderResult.HasDeliveries, PurchaseOrderRepository.Close(po, User))
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.DeleteBatch(batch))
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.Close(po, User))
        Assert.AreEqual("closed", PurchaseOrderRepository.GetOrder(po)("state").ToString())
        Assert.AreEqual(BatchResult.OrderClosed, DeliveryRepository.CreateBatchFromOrder(po, Date.Today, User, batch, busy))
    End Sub

    <TestMethod>
    Public Sub SendingTheBatch_FailsIfTheOrderWasClosedMeanwhile()
        Dim po As Integer = NewSentOrder({(1, 10D, "piece", 1D, 78D)})
        Dim batch As Integer
        Dim busy As String = ""
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CreateBatchFromOrder(po, Date.Today, User, batch, busy))
        Db.NonQuery("UPDATE purchase_orders SET status = 'closed' WHERE id = @p", Db.Params("@p", po))
        Dim s As Decimal = Stock(1)
        Assert.AreEqual(BatchResult.OrderClosed, DeliveryRepository.SendToInventory(batch, User))
        Assert.AreEqual(s, Stock(1))
        Assert.AreEqual("checking", DeliveryRepository.GetBatch(batch)("status").ToString())
    End Sub

    <TestMethod>
    Public Sub DraftOrder_CanBeChangedSentBackAndCancelled()
        Dim po As Integer
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.Create(Supplier, Date.Today, Nothing, "", User, po))
        Assert.AreEqual(OrderResult.Empty, PurchaseOrderRepository.MarkSent(po, "print", User))
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.SaveLine(po, 5, 2.5D, "piece", 1D, 140D, True))
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.SaveLine(po, 5, 3.25D, "piece", 1D, 140D, True))
        Assert.AreEqual(1, PurchaseOrderRepository.GetLines(po).Rows.Count)
        Assert.AreEqual(455D, Convert.ToDecimal(PurchaseOrderRepository.GetOrder(po)("total_cost")))
        Assert.AreEqual(OrderResult.Invalid, PurchaseOrderRepository.SaveLine(po, 1, 2.5D, "piece", 1D, 78D, True))
        Assert.AreEqual(OrderResult.Invalid, PurchaseOrderRepository.SaveLine(po, 1, 2D, "pack", 1D, 78D, True))
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.MarkSent(po, "print", User))
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.MarkSent(po, "email", User))
        Assert.AreEqual("print, email", PurchaseOrderRepository.GetOrder(po)("sent_via").ToString())
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.BackToDraft(po))
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.RemoveLine(po, CInt(PurchaseOrderRepository.GetLines(po).Rows(0)("id"))))
        Assert.AreEqual(0D, Convert.ToDecimal(PurchaseOrderRepository.GetOrder(po)("total_cost")))
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.Cancel(po, User))
        Assert.AreEqual("cancelled", PurchaseOrderRepository.GetOrder(po)("state").ToString())
        Assert.AreEqual(OrderResult.WrongStatus, PurchaseOrderRepository.DeleteDraft(po))
    End Sub

    <TestMethod>
    Public Sub OrderCost_IsLockedToTheSuppliersLastPrice()
        ' product 1 was delivered by this supplier at its seed cost
        Dim last As DataRow = PurchaseOrderRepository.GetLastPrice(Supplier, 1)
        Assert.IsNotNull(last)
        Dim po As Integer
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.Create(Supplier, Date.Today, Nothing, "", User, po))
        Dim cost As Decimal = Convert.ToDecimal(last("cost_price"))
        Assert.AreEqual(OrderResult.PriceLocked, PurchaseOrderRepository.SaveLine(po, 1, 5D, "piece", 1D, cost + 1D, False))
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.SaveLine(po, 1, 5D, "piece", 1D, cost, False))
        Assert.AreEqual(OrderResult.Ok, PurchaseOrderRepository.DeleteDraft(po))
    End Sub

    <TestMethod>
    Public Sub OrdinaryBatch_StillWorksLikeBefore()
        Dim batch As Integer
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CreateBatch(Supplier, Date.Today, User, batch))
        Assert.AreEqual("draft", DeliveryRepository.GetBatch(batch)("status").ToString())
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.SaveItem(batch, 6, 10D, "piece", 1D, 30D, 45D, True))
        ' an ordinary draft is not checked
        Assert.AreEqual(BatchResult.NotDraft, DeliveryRepository.CheckLine(batch, CInt(DeliveryRepository.GetItems(batch).Rows(0)("id")), 10D, 1D, 0D, 0D, 30D, 45D, True))
        Dim s As Decimal = Stock(6)
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.SendToInventory(batch, User))
        Assert.AreEqual(s + 10D, Stock(6))
        Assert.AreEqual(0, Returns(batch).Rows.Count)
        Assert.AreEqual(10D, Convert.ToDecimal(DeliveryRepository.GetItems(batch).Rows(0)("qty_remaining")))
    End Sub

    <TestMethod>
    Public Sub ItemsOfTheOrder_AddedByHand_StillCount()
        Dim po As Integer = NewSentOrder({(1, 10D, "piece", 1D, 78D), (2, 5D, "piece", 1D, 112D)})
        Dim batch As Integer
        Dim busy As String = ""
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.CreateBatchFromOrder(po, Date.Today, User, batch, busy))
        Dim line2 As DataRow = Line(DeliveryRepository.GetItems(batch), 2)
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.RemoveItem(batch, CInt(line2("id"))))
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.SaveItem(batch, 2, 5D, "piece", 1D, 112D, 330D, True))
        Assert.AreEqual(1L, Convert.ToInt64(Line(DeliveryRepository.GetItems(batch), 2)("on_order")))
        ' an item that is not on the order is added like today
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.SaveItem(batch, 6, 4D, "piece", 1D, 30D, 45D, True))
        Assert.AreEqual(BatchResult.Ok, DeliveryRepository.SendToInventory(batch, User))
        Assert.AreEqual("received", PurchaseOrderRepository.GetOrder(po)("state").ToString())
    End Sub
End Class
