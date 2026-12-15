Option Strict On
Option Explicit On

Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Imaging
Imports System.Runtime.InteropServices

''' <summary>
''' Turns a drawn slip into the dots a 58 mm receipt printer understands (ESC/POS), so it can print without a Windows driver.
''' </summary>
Public Module SlipBytes

    ''' <summary>The printable width of a 58 mm roll: 48 mm at 8 dots per mm.</summary>
    Public Const DotsWide As Integer = 384
    Private Const DotsPerInch As Single = 203.0F
    ''' <summary>The picture goes in strips: cheap printers have little memory.</summary>
    Private Const StripHeight As Integer = 64
    ''' <summary>2 mm of blank paper under a slip.</summary>
    Private Const BlankBelow As Integer = 16
    ''' <summary>Sent after the last slip: blank paper so it can be torn off below the text.</summary>
    Public ReadOnly Feed As Byte() = {&H1B, &H64, 3}

    ''' <summary>Draws a slip of this height (in the units of ReceiptRenderer, 1/100 inch) and returns it as printer bytes.</summary>
    Public Function FromDrawing(height As Single, draw As Action(Of Graphics)) As Byte()
        Using bmp As Bitmap = Picture(height, draw)
            Return FromPicture(bmp)
        End Using
    End Function

    ''' <summary>
    ''' The slip as a picture with exactly the printer's dots. Text can come out taller here than it was measured, so there is
    ''' spare room at the bottom; the blank part is cut off again afterwards.
    ''' </summary>
    Public Function Picture(height As Single, draw As Action(Of Graphics)) As Bitmap
        Using big As New Bitmap(DotsWide, CInt(Math.Ceiling((height * 1.2F + 60.0F) / 100.0F * DotsPerInch)), PixelFormat.Format32bppArgb)
            big.SetResolution(DotsPerInch, DotsPerInch)
            Using g As Graphics = Graphics.FromImage(big)
                g.Clear(Color.White)
                g.PageUnit = GraphicsUnit.Inch
                g.PageScale = 0.01F
                g.TranslateTransform((DotsWide / DotsPerInch * 100.0F - ReceiptRenderer.PaperWidth) / 2.0F, 0.0F)
                draw(g)
            End Using
            Return big.Clone(New Rectangle(0, 0, big.Width, Math.Min(big.Height, UsedHeight(big) + BlankBelow)), big.PixelFormat)
        End Using
    End Function

    ''' <summary>How many rows there are down to the last dark dot.</summary>
    Private Function UsedHeight(bmp As Bitmap) As Integer
        Dim pixels As Integer() = ReadPixels(bmp)
        For i As Integer = pixels.Length - 1 To 0 Step -1
            If IsDark(pixels(i)) Then Return i \ bmp.Width + 1
        Next
        Return 1
    End Function

    Private Function ReadPixels(bmp As Bitmap) As Integer()
        Dim pixels(bmp.Width * bmp.Height - 1) As Integer
        Dim data As BitmapData = bmp.LockBits(New Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb)
        Try
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length)
        Finally
            bmp.UnlockBits(data)
        End Try
        Return pixels
    End Function

    ''' <summary>The picture in black dots.</summary>
    Public Function FromPicture(bmp As Bitmap) As Byte()
        Dim w As Integer = bmp.Width
        Dim h As Integer = bmp.Height
        Dim pixels As Integer() = ReadPixels(bmp)

        Dim rowBytes As Integer = (w + 7) \ 8
        Dim out As New List(Of Byte)(rowBytes * h + 100)
        out.AddRange(New Byte() {&H1B, &H40})                       ' start fresh
        For top As Integer = 0 To h - 1 Step StripHeight
            Dim rows As Integer = Math.Min(StripHeight, h - top)
            out.AddRange(New Byte() {&H1D, &H76, &H30, 0, CByte(rowBytes And &HFF), CByte(rowBytes >> 8), CByte(rows And &HFF), CByte(rows >> 8)})
            For y As Integer = top To top + rows - 1
                For b As Integer = 0 To rowBytes - 1
                    Dim v As Integer = 0
                    For bit As Integer = 0 To 7
                        Dim x As Integer = b * 8 + bit
                        If x < w AndAlso IsDark(pixels(y * w + x)) Then v = v Or (&H80 >> bit)
                    Next
                    out.Add(CByte(v))
                Next
            Next
        Next
        Return out.ToArray()
    End Function

    Private Function IsDark(argb As Integer) As Boolean
        Dim c As Color = Color.FromArgb(argb)
        Return c.R * 3 + c.G * 6 + c.B < 1650           ' lighter than this stays white (10 parts of 255 = 2550)
    End Function

End Module
