Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class CostingAndTypingTests


    <TestMethod>
    Public Sub ByWeight_ShowsMarginAndNoExtraZeros()
        Dim r As CostPreview = CostPreview.Make("kilo", "piece", 300D, 1D, 450D, 3000D, 5000D)
        Assert.AreEqual(150000D, r.Profit.Value)
        Assert.IsTrue(r.Text.Contains("(10.0% margin)"))
        Assert.IsTrue(r.Text.Contains(ChrW(&H20B1) & "4,500.00, profit " & ChrW(&H20B1) & "500.00"))
        Assert.IsTrue(r.Text.Contains("450 kg x " & ChrW(&H20B1) & "3,000.00 = " & ChrW(&H20B1) & "1,350,000.00"))
        Assert.IsFalse(r.Text.Contains("4,500.0000"))
    End Sub

    <TestMethod>
    Public Sub ByWeight_KeepsDecimalsThatMatter()
        ' 10 kg x 100 = 1,000 over 3 pieces = 333.3333 each
        Assert.IsTrue(CostPreview.Make("kilo", "piece", 3D, 1D, 10D, 100D, 400D).Text.Contains("333.3333"))
    End Sub

    <TestMethod>
    Public Sub Piece_Pack_AndKiloItems()
        Dim piece As CostPreview = CostPreview.Make("piece", "piece", 10D, 1D, 0D, 80D, 100D)
        Assert.AreEqual(200D, piece.Profit.Value)
        Assert.IsTrue(piece.Text.Contains("20.0% margin"))

        ' 2 packs of 50 at 850 = 17 each, sold at 20
        Dim pack As CostPreview = CostPreview.Make("pack", "piece", 2D, 50D, 0D, 850D, 20D)
        Assert.AreEqual(300D, pack.Profit.Value)
        Assert.IsTrue(pack.Text.Contains("15.0% margin"))
        Assert.IsTrue(pack.Text.Contains("17.00"))

        ' 2.5 kg of nails at 60 sold at 75
        Dim kilo As CostPreview = CostPreview.Make("piece", "kilo", 2.5D, 1D, 0D, 60D, 75D)
        Assert.AreEqual(37.5D, kilo.Profit.Value)
        Assert.IsTrue(kilo.Text.Contains("Per kilo"))
    End Sub

    <TestMethod>
    Public Sub Loss_AndNoPriceYet()
        Dim loss As CostPreview = CostPreview.Make("piece", "piece", 1D, 1D, 0D, 100D, 80D)
        Assert.AreEqual(-20D, loss.Profit.Value)
        Assert.IsTrue(loss.Text.StartsWith("Loss "))
        Dim none As CostPreview = CostPreview.Make("piece", "piece", 10D, 1D, 0D, 80D, 0D)
        Assert.IsFalse(none.Profit.HasValue)
        Assert.IsTrue(none.Text.Contains("800.00"))
        Assert.AreEqual("", CostPreview.Make("kilo", "piece", 0D, 1D, 10D, 5D, 5D).Text)
    End Sub

    <TestMethod>
    Public Sub SuggestedPrices_GiveTheirMargin()
        Assert.AreEqual(100D, SellingPriceRules.PriceForMargin(80D, 20D))
        Assert.AreEqual(5000D, SellingPriceRules.PriceForMargin(4500D, 10D))
        Assert.AreEqual(416.67D, SellingPriceRules.PriceForMargin(333.3333D, 20D))
        Assert.AreEqual(0D, SellingPriceRules.PriceForMargin(0D, 20D))
        Assert.AreEqual(0D, SellingPriceRules.PriceForMargin(80D, 100D))
        Assert.AreEqual("", SellingPriceRules.SuggestedPrices(0D))
        Dim s As String = SellingPriceRules.SuggestedPrices(80D)
        Assert.IsTrue(s.Contains("88.89 for 10%") AndAlso s.Contains("100.00 for 20%") AndAlso s.Contains("114.29 for 30%"))
        ' by weight, shown before and after a price is typed
        Assert.IsTrue(CostPreview.Make("kilo", "piece", 300D, 1D, 450D, 3000D, 0D).Text.Contains("5,625.00 for 20%"))
        Assert.IsTrue(CostPreview.Make("kilo", "piece", 300D, 1D, 450D, 3000D, 5000D).Text.Contains("5,625.00 for 20%"))
    End Sub

    <TestMethod>
    Public Sub NumberBox_RefusesMoreThanItsMaximum()
        Assert.IsTrue(InputRules.StaysWithin(InputKind.Money, "50", 50D))
        Assert.IsTrue(InputRules.StaysWithin(InputKind.Money, "50.00", 50D))
        Assert.IsTrue(InputRules.StaysWithin(InputKind.Money, "", 50D))
        Assert.IsTrue(InputRules.StaysWithin(InputKind.Money, ".", 50D))
        Assert.IsFalse(InputRules.StaysWithin(InputKind.Money, "51", 50D))
        Assert.IsFalse(InputRules.StaysWithin(InputKind.Money, "982189892", 50D))
        Assert.IsFalse(InputRules.StaysWithin(InputKind.Money, "50.01", 50D))
        Assert.IsTrue(InputRules.StaysWithin(InputKind.Title, "982189892", 50D))
    End Sub

    <TestMethod>
    Public Sub AccountNumber_HasNoLetters()
        Assert.IsTrue(InputRules.IsTextAllowed(InputKind.AccountNumber, "0917 123-4567"))
        Assert.IsFalse(InputRules.IsTextAllowed(InputKind.AccountNumber, "0917a"))
        Assert.AreEqual("", PaymentRepository.AccountProblem("ewallet", "Darwin Trading", "09171234567"))
        Assert.AreNotEqual("", PaymentRepository.AccountProblem("ewallet", "Darwin Trading", "0917123456"))
        Assert.AreEqual("", PaymentRepository.AccountProblem("bank", "Darwin Trading", "0912 3456 78"))
    End Sub

    <TestMethod>
    Public Sub AccountNumber_FitsTheTypeOfPayment()
        Dim check = Function(kind As String, number As String) PaymentRepository.AccountProblem(kind, "Darwin Trading", number)
        Assert.AreEqual("", check("ewallet", "0917-123-4567"))
        Assert.AreNotEqual("", check("ewallet", "091712345678"))
        Assert.AreNotEqual("", check("ewallet", "6789876578765787687"))
        Assert.AreNotEqual("", check("ewallet", "12345678901"))
        Assert.AreEqual("", check("bank", "1234567890"))
        Assert.AreEqual("", check("bank", "1234 5678 9012 3456"))
        Assert.AreNotEqual("", check("bank", "123456789"))
        Assert.AreNotEqual("", check("bank", "12345678901234567"))
        Assert.AreEqual("", check("other", "1234"))
        Assert.AreNotEqual("", check("other", "123"))
        Assert.AreNotEqual("", check("card", "123456789012345678901"))
        Assert.AreNotEqual("", check("bank", "12345abcde"))
    End Sub

    <TestMethod>
    Public Sub ProductText_RandomTypingIsRefused()
        Assert.AreEqual("", ProductTextRules.Problem("Product name", "L bar"))
        Assert.AreEqual("", ProductTextRules.Problem("Product name", "Galvanized Tie Wire #16"))
        Assert.AreEqual("", ProductTextRules.Problem("Size", "1-1/2x1-1/2x3mm"))
        Assert.AreNotEqual("", ProductTextRules.Problem("Product name", "asdkjhaskjdhaskjdhaksjdh"))
        Assert.AreNotEqual("", ProductTextRules.Problem("Product name", "aaaaaaa"))
        Assert.AreEqual("", ProductTextRules.Problem("Size", "100000"))
    End Sub

    <TestMethod>
    Public Sub BoxText_OnlyWhenSet()
        Assert.AreEqual("50 pcs", BoxRules.PerBoxText(50D))
        Assert.AreEqual("-", BoxRules.PerBoxText(DBNull.Value))
        Assert.AreEqual("-", BoxRules.PerBoxText(Nothing))
    End Sub

End Class
