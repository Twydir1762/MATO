Imports System.Drawing.Drawing2D

Friend Class ViewportPictureBox
    Inherits PictureBox

    Private imageBounds As New Rectangle(0, 0, 552, 492)
    Private ReadOnly horizontal As New HScrollBar With {.Dock = DockStyle.Bottom}
    Private ReadOnly vertical As New VScrollBar With {.Dock = DockStyle.Right}
    Public Event PaintSaved As PaintEventHandler
    Private backgroundLayer As Bitmap
    Private layerValid As Boolean
    Private previewOnly As Boolean
    Private ReadOnly settleTimer As New Timer With {.Interval = 110}

    Public Sub InvalidatePreview()
        previewOnly = True
        Try
            Invalidate()
        Finally
            previewOnly = False
        End Try
    End Sub

    Protected Overrides Sub OnInvalidated(e As InvalidateEventArgs)
        If Not previewOnly Then layerValid = False
        MyBase.OnInvalidated(e)
    End Sub

    Private Sub ViewMoved()
        settleTimer.Stop()
        settleTimer.Start()
        Invalidate()
    End Sub

    Private Sub FinishMovement(sender As Object, e As EventArgs)
        settleTimer.Stop()
        Invalidate()
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then
            settleTimer.Dispose()
            backgroundLayer?.Dispose()
        End If
        MyBase.Dispose(disposing)
    End Sub

    Public Event PaintOverlay As PaintEventHandler

    Public Sub New()
        SetStyle(ControlStyles.OptimizedDoubleBuffer Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.ResizeRedraw, True)
        AddHandler settleTimer.Tick, AddressOf FinishMovement
        Controls.Add(horizontal)
        Controls.Add(vertical)
        AddHandler horizontal.Scroll, AddressOf ScrollImage
        AddHandler vertical.Scroll, AddressOf ScrollImage
    End Sub

    Public Property ImageSize As Size
        Get
            Return imageBounds.Size
        End Get
        Set(value As Size)
            SetImageBounds(imageBounds.X, imageBounds.Y, value.Width, value.Height)
        End Set
    End Property

    Public Shadows Property ImageLocation As Point
        Get
            Return imageBounds.Location
        End Get
        Set(value As Point)
            SetImageBounds(value.X, value.Y, imageBounds.Width, imageBounds.Height)
        End Set
    End Property

    Public Property ImageWidth As Integer
        Get
            Return imageBounds.Width
        End Get
        Set(value As Integer)
            ImageSize = New Size(value, imageBounds.Height)
        End Set
    End Property

    Public Property ImageHeight As Integer
        Get
            Return imageBounds.Height
        End Get
        Set(value As Integer)
            ImageSize = New Size(imageBounds.Width, value)
        End Set
    End Property

    Public ReadOnly Property ImageLeft As Integer
        Get
            Return imageBounds.X
        End Get
    End Property

    Public ReadOnly Property ImageTop As Integer
        Get
            Return imageBounds.Y
        End Get
    End Property

    Public ReadOnly Property ImageRectangle As Rectangle
        Get
            Return New Rectangle(Point.Empty, imageBounds.Size)
        End Get
    End Property

    Private ReadOnly Property ViewRectangle As Rectangle
        Get
            Return New Rectangle(0, 0, Math.Max(0, ClientSize.Width - vertical.Width),
                                 Math.Max(0, ClientSize.Height - horizontal.Height))
        End Get
    End Property

    Public Sub SetImageBounds(x As Integer, y As Integer, width As Integer, height As Integer)
        imageBounds = New Rectangle(x, y, Math.Max(1, width), Math.Max(1, height))
        UpdateScrollBars()
        ViewMoved()
    End Sub

    Public Function ScreenToImage(point As Point) As Point
        Dim local = PointToClient(point)
        Return New Point(local.X - imageBounds.X, local.Y - imageBounds.Y)
    End Function

    Public Function ImageToScreen(point As Point) As Point
        Return PointToScreen(New Point(point.X + imageBounds.X, point.Y + imageBounds.Y))
    End Function

    Private Sub UpdateScrollBars()
        If horizontal Is Nothing OrElse vertical Is Nothing Then Return
        ConfigureScrollBar(horizontal, imageBounds.Width, ViewRectangle.Width, imageBounds.X)
        ConfigureScrollBar(vertical, imageBounds.Height, ViewRectangle.Height, imageBounds.Y)
    End Sub

    Private Shared Sub ConfigureScrollBar(bar As ScrollBar, extent As Integer, viewport As Integer, offset As Integer)
        bar.Minimum = Math.Min(0, -offset)
        bar.Maximum = Math.Max(extent, -offset + viewport) - 1
        bar.LargeChange = Math.Max(1, viewport)
        bar.SmallChange = 30
        bar.Value = Math.Clamp(-offset, bar.Minimum, Math.Max(bar.Minimum, bar.Maximum - bar.LargeChange + 1))
    End Sub

    Private Sub ScrollImage(sender As Object, e As ScrollEventArgs)
        If sender Is horizontal Then
            imageBounds.X = -e.NewValue
        Else
            imageBounds.Y = -e.NewValue
        End If
        ViewMoved()
    End Sub

    Protected Overrides Sub OnMouseWheel(e As MouseEventArgs)
        ImageLocation = New Point(imageBounds.X, imageBounds.Y + CInt(e.Delta / 120.0 * 90))
        Dim handled = TryCast(e, HandledMouseEventArgs)
        If handled IsNot Nothing Then handled.Handled = True
    End Sub

    Private Function ImageMouseEvent(e As MouseEventArgs) As MouseEventArgs
        Return New MouseEventArgs(e.Button, e.Clicks, e.X - imageBounds.X, e.Y - imageBounds.Y, e.Delta)
    End Function

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        If ViewRectangle.Contains(e.Location) AndAlso imageBounds.Contains(e.Location) Then
            MyBase.OnMouseDown(ImageMouseEvent(e))
        End If
    End Sub

    Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
        MyBase.OnMouseUp(ImageMouseEvent(e))
    End Sub

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        If Capture OrElse ViewRectangle.Contains(e.Location) Then MyBase.OnMouseMove(ImageMouseEvent(e))
    End Sub

    Protected Overrides Sub OnMouseClick(e As MouseEventArgs)
        If ViewRectangle.Contains(e.Location) AndAlso imageBounds.Contains(e.Location) Then
            MyBase.OnMouseClick(ImageMouseEvent(e))
        End If
    End Sub

    Protected Overrides Sub OnMouseDoubleClick(e As MouseEventArgs)
        If ViewRectangle.Contains(e.Location) AndAlso imageBounds.Contains(e.Location) Then
            MyBase.OnMouseDoubleClick(ImageMouseEvent(e))
        End If
    End Sub

    Protected Overrides Sub OnResize(e As EventArgs)
        MyBase.OnResize(e)
        UpdateScrollBars()
    End Sub

    Protected Overrides Sub OnPaintBackground(e As PaintEventArgs)
        e.Graphics.Clear(BackColor)
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim visible = Rectangle.Intersect(ViewRectangle, imageBounds)
        If visible.Width <= 0 OrElse visible.Height <= 0 Then Return
        If backgroundLayer Is Nothing OrElse backgroundLayer.Size <> visible.Size Then
            backgroundLayer?.Dispose()
            backgroundLayer = New Bitmap(visible.Width, visible.Height, Imaging.PixelFormat.Format32bppPArgb)
            backgroundLayer.SetResolution(e.Graphics.DpiX, e.Graphics.DpiY)
            layerValid = False
        End If
        Dim imageClip = visible
        imageClip.Offset(-imageBounds.X, -imageBounds.Y)
        If Not layerValid Then
            Using graphics As Graphics = System.Drawing.Graphics.FromImage(backgroundLayer)
                graphics.Clear(BackColor)
                graphics.TranslateTransform(-visible.X, -visible.Y)
                If Image IsNot Nothing Then
                    graphics.InterpolationMode = If(settleTimer.Enabled AndAlso imageBounds.Width > Image.Width,
                                                    InterpolationMode.NearestNeighbor, InterpolationMode.Bilinear)
                    graphics.PixelOffsetMode = PixelOffsetMode.Half
                    Dim source As New RectangleF(
                        CSng((visible.X - imageBounds.X) * CDbl(Image.Width) / imageBounds.Width),
                        CSng((visible.Y - imageBounds.Y) * CDbl(Image.Height) / imageBounds.Height),
                        CSng(visible.Width * CDbl(Image.Width) / imageBounds.Width),
                        CSng(visible.Height * CDbl(Image.Height) / imageBounds.Height))
                    graphics.DrawImage(Image, visible, source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel)
                    graphics.PixelOffsetMode = PixelOffsetMode.Default
                End If
                graphics.TranslateTransform(imageBounds.X, imageBounds.Y)
                RaiseEvent PaintSaved(Me, New PaintEventArgs(graphics, imageClip))
            End Using
            layerValid = True
        End If
        Dim state = e.Graphics.Save()
        Try
            e.Graphics.SetClip(visible, CombineMode.Intersect)
            e.Graphics.DrawImageUnscaled(backgroundLayer, visible.Location)
            e.Graphics.TranslateTransform(imageBounds.X, imageBounds.Y)
            RaiseEvent PaintOverlay(Me, New PaintEventArgs(e.Graphics, imageClip))
        Finally
            e.Graphics.Restore(state)
        End Try
    End Sub
End Class
