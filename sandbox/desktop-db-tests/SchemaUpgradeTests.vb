Option Strict On
Option Explicit On

Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>
''' Run against a version 12 database (reset-db.sh with Database/14 left out), the app's own start-up check must
''' upgrade it to the version it needs. Against a database that is already current it just confirms the version.
''' </summary>
<TestClass>
Public Class SchemaUpgradeTests

    <TestMethod>
    Public Sub StartUpCheckBringsTheDatabaseToTheRequiredVersion()
        Dim s As New ConnectionSettings()
        s.Server = "127.0.0.1"
        s.Port = 3306
        s.Database = "dtsims2_db"
        s.User = "dtsims_sandbox"
        s.Password = "sandbox-only"
        Db.Configure(s)
        Dim msg As String = ""
        Assert.AreEqual(DbStatus.Ok, Db.CheckStatus(msg), msg)
        Assert.AreEqual(Db.RequiredSchemaVersion, Convert.ToInt32(Db.Scalar("SELECT MAX(version) FROM schema_version")))
        Assert.AreEqual(1, Convert.ToInt32(Db.Scalar(
            "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = 'purchase_orders'")))
        StringAssert.Contains(Convert.ToString(Db.Scalar(
            "SELECT column_type FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'deliveries' AND column_name = 'status'")), "'checking'")
        ' running the check again changes nothing and still succeeds
        Assert.AreEqual(DbStatus.Ok, Db.CheckStatus(msg), msg)
    End Sub

End Class
