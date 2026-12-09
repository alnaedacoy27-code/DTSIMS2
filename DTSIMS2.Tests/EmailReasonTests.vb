Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports DTSIMS2

''' <summary>A failed email shows the real reason, not only "Failure sending mail."</summary>
<TestClass>
Public Class EmailReasonTests

    <TestMethod>
    Public Sub Reason_AddsEveryInnerMessage()
        Dim ex As New Net.Mail.SmtpException("Failure sending mail.",
                        New System.IO.IOException("Unable to read data from the transport connection.",
                            New Exception("An existing connection was forcibly closed by the remote host.")))
        Assert.AreEqual("Failure sending mail. > Unable to read data from the transport connection. > " &
                        "An existing connection was forcibly closed by the remote host.", EmailService.Reason(ex))
    End Sub

    <TestMethod>
    Public Sub Reason_SkipsRepeatsAndBlanks()
        Dim ex As New Exception("Same", New Exception("Same", New Exception("")))
        Assert.AreEqual("Same", EmailService.Reason(ex))
    End Sub
    <TestMethod>
    Public Sub RefusedSignIn_IsRecognised()
        Assert.IsTrue(EmailService.LooksLikeRefusedSignIn("Failure sending mail. > Unable to read data from the transport connection: net_io_connectionclosed."))
        Assert.IsTrue(EmailService.LooksLikeRefusedSignIn("535 5.7.8 Username and Password not accepted"))
        Assert.IsFalse(EmailService.LooksLikeRefusedSignIn("No such host is known"))
    End Sub
End Class
