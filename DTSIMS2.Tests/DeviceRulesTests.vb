Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports DTSIMS2
Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class DeviceRulesTests

    Private Shared ReadOnly Today As New DateTime(2026, 12, 16, 9, 0, 0)

    <TestMethod>
    Public Sub PortsToTry_AsksThreeTimes_AndAgainAfterReplugging()
        Dim tries As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        For i As Integer = 1 To 3
            Assert.AreEqual(1, DeviceRules.PortsToTry(tries, New String() {"COM10"}, "").Count)
        Next
        Assert.AreEqual(0, DeviceRules.PortsToTry(tries, New String() {"COM10"}, "").Count)
        Assert.AreEqual(0, DeviceRules.PortsToTry(tries, New String() {}, "").Count)
        Assert.AreEqual(1, DeviceRules.PortsToTry(tries, New String() {"COM10"}, "").Count)
    End Sub

    <TestMethod>
    Public Sub PortsToTry_NeverAsksTheCashDrawer()
        Dim tries As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        CollectionAssert.AreEqual(New String() {"COM10"}, DeviceRules.PortsToTry(tries, New String() {"COM3", "COM10"}, "com3").ToArray())
    End Sub

    <TestMethod>
    Public Sub Prints_AreStuck_WhenThePrinterCannotPrint_OrTheyWaitLong()
        Assert.IsFalse(DeviceRules.JobsAreStuck(0, 0R, False))
        Assert.IsFalse(DeviceRules.JobsAreStuck(1, 0.2R, True))
        Assert.IsTrue(DeviceRules.JobsAreStuck(1, 5.0R, True))
        Assert.IsTrue(DeviceRules.JobsAreStuck(1, 0.2R, False))
        Assert.AreEqual("none", DeviceRules.JobsText(0, False))
        Assert.AreEqual("1 print is waiting", DeviceRules.JobsText(1, False))
        Assert.AreEqual("3 prints are stuck", DeviceRules.JobsText(3, True))
    End Sub

    <TestMethod>
    Public Sub PrinterAdvice_SaysWhatToDo()
        Assert.AreEqual("", DeviceRules.PrinterAdvice("Ready", False))
        Assert.AreEqual("Switch it on and check the cable.", DeviceRules.PrinterAdvice("Offline: switched off or unplugged", True))
        StringAssert.Contains(DeviceRules.PrinterAdvice("Out of paper", False), "paper roll")
        Assert.AreEqual("Switch it off and on again.", DeviceRules.PrinterAdvice("Ready", True))
        For Each s As String In {"Offline", "Out of paper", "Cover is open", "Paper jam", "Stopped", "Unknown", "Ready"}
            Assert.IsTrue(DeviceRules.PrinterAdvice(s, True).Length <= 50, s)          ' one short sentence, always
        Next
    End Sub

    <TestMethod>
    Public Sub PaperFromReplies_ReadsTheStatusBytes()
        Assert.AreEqual("Paper is in", DeviceRules.PaperFromReplies(&H12, &H12))        ' what the shop's POS-58 answers with a roll in
        Assert.AreEqual("Out of paper", DeviceRules.PaperFromReplies(&H72, &H12))
        Assert.AreEqual("Out of paper", DeviceRules.PaperFromReplies(&H12, &H32))
        Assert.AreEqual("Cover is open", DeviceRules.PaperFromReplies(&H12, &H16))
        Assert.AreEqual("Paper is low", DeviceRules.PaperFromReplies(&H1E, -1))
        Assert.AreEqual("", DeviceRules.PaperFromReplies(-1, -1))
        Assert.AreEqual("", DeviceRules.PaperFromReplies(&HFF, &H12))
        Assert.AreEqual("", DeviceRules.PaperFromReplies(0, 0))
    End Sub

    <TestMethod>
    Public Sub Paper_IsAskedOnlyOnReceiptPrinters_AndNotDuringAPrint()
        Assert.IsTrue(DeviceRules.LooksLikeReceiptPrinter("DARWIN-TRADING-POS-58", "POS-58 11.3.0.1"))
        Assert.IsFalse(DeviceRules.LooksLikeReceiptPrinter("HP LaserJet", "HP Universal"))
        Assert.IsTrue(DeviceRules.MayAskAboutPaper(0, 0R))
        Assert.IsFalse(DeviceRules.MayAskAboutPaper(1, 0.05R))
        Assert.IsTrue(DeviceRules.MayAskAboutPaper(1, 3.0R))
    End Sub

    <TestMethod>
    Public Sub EmailProblem_IsPlain_AndNeverNamesThePerson()
        Dim t As String = DeviceRules.EmailProblem("Could not email an unlock code to 'juan': The mail server did not accept the sign-in name and password.")
        StringAssert.Contains(t, "app password")
        Assert.IsFalse(t.Contains("juan"))
        StringAssert.Contains(DeviceRules.EmailProblem("x: The remote name could not be resolved: 'smtp.gmail.com'"), "internet")
        Assert.IsFalse(DeviceRules.EmailProblem("to 'juan': something odd").Contains("juan"))
    End Sub

    <TestMethod>
    Public Sub DrawerLine_NamesWhoAndWhoApproved()
        Assert.AreEqual("Dec 15, 2:30 PM  -  Ana, approved by Darwin  (TILL-1)",
            DeviceRules.DrawerLine("DRAWER_OPEN", "Cash drawer opened without a sale by Ana, approved by Darwin", "ana", "TILL-1", New DateTime(2026, 12, 15, 14, 30, 0), Today))
        Assert.AreEqual("Dec 15, 2025, 2:30 PM  -  ana, testing it in Devices",
            DeviceRules.DrawerLine("DEVICE_TEST", "Opened the cash drawer to test it", "ana", "", New DateTime(2025, 12, 15, 14, 30, 0), Today))
    End Sub
    <TestMethod>
    Public Sub PrintProblem_SaysWhatToDo_AndNeverStopsAPrinterThatCannotSay()
        For Each state As String In {"Not plugged in", "Not connected", "Bluetooth is off", "Out of paper", "Cover is open", "No receipt printer"}
            Assert.AreNotEqual("", DeviceRules.PrintProblem(state), state)
            Assert.AreEqual("", DeviceRules.PrinterReadyText(state), state)
        Next
        For Each state As String In {"", Nothing, "Ready", "Paper is in", "Paper is low", "Printing", "Unknown"}
            Assert.AreEqual("", DeviceRules.PrintProblem(state))
        Next
        Assert.AreEqual("Printer ready, paper is in.", DeviceRules.PrinterReadyText("Paper is in"))
        Assert.IsTrue(DeviceRules.IsFilePrinter("Microsoft Print to PDF"))
        Assert.IsFalse(DeviceRules.IsFilePrinter("DARWIN-TRADING-POS-58"))
    End Sub

    <TestMethod>
    Public Sub PrintInBackground_HandsBackTheProblem_InsteadOfLettingItEscape()
        Dim work As System.Threading.Tasks.Task(Of Exception) = PrinterTools.InBackground(Sub() Throw New PrinterProblemException("off"))
        work.Wait()
        Assert.IsFalse(work.IsFaulted)
        Assert.IsInstanceOfType(work.Result, GetType(PrinterProblemException))
        Assert.AreEqual("off", work.Result.Message)
        Assert.IsNull(PrinterTools.InBackground(Sub() Return).Result)
    End Sub

End Class
