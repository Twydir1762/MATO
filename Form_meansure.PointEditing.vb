Imports System.Drawing.Drawing2D

Partial Public Class Form_meansure
    Private ReadOnly editPointsButton As New ToolStripButton("Edit points") With {
        .CheckOnClick = True, .DisplayStyle = ToolStripItemDisplayStyle.Image,
        .AccessibleName = "Edit points",
        .ToolTipText = "Edit points: Enter applies and exits, Delete removes, Ctrl+Z undoes"}
    Private selectedEditArm As Integer
    Private selectedEditPoint As Integer = -1
    Private dragSnapshot As PointEditSnapshot
    Private ReadOnly pointUndo As New Stack(Of PointEditSnapshot)

    Private Class PointEditSnapshot
        Public Group As my_points
        Public Arm As Integer
        Public Points As Point()
        Public Count As Integer
        Public Value As Single
        Public HistoryPoint As Point
        Public Scale As Double
    End Class

    Private ReadOnly Property EditingPoints As Boolean
        Get
            Return editPointsButton.Checked
        End Get
    End Property

    Private ReadOnly Property EditList As ListView
        Get
            Return If(mode_type = 0, ListView2, ListView1)
        End Get
    End Property

    Private Sub InitializePointEditing(sender As Object, e As EventArgs) Handles MyBase.Load
        Dim resources As New System.ComponentModel.ComponentResourceManager(GetType(Form_meansure))
        editPointsButton.Image = DirectCast(resources.GetObject("EditPoints.Image"), Image)
        ToolStrip1.Items.Insert(ToolStrip1.Items.IndexOf(TS_Size) + 1, editPointsButton)
        AddHandler editPointsButton.CheckedChanged, AddressOf TogglePointEditing
        AddHandler ListView1.SelectedIndexChanged, AddressOf EditSelectionChanged
        AddHandler ListView2.SelectedIndexChanged, AddressOf EditSelectionChanged
        AddHandler Picture.MouseCaptureChanged, AddressOf EditCaptureChanged
    End Sub

    Private Sub TogglePointEditing(sender As Object, e As EventArgs)
        CancelPointDrag()
        selectedEditPoint = -1
        pointUndo.Clear()
        If editPointsButton.Checked Then
            If EditList.SelectedIndices.Count <> 1 OrElse
                (mode_type = 0 AndAlso EditList.SelectedItems(0).SubItems(2).Text <> "lines") Then
                editPointsButton.Checked = False
                ToolStripStatusLabel1.Text = If(mode_type = 0, "Select a saved line measurement first", "Select a chromosome first")
                Return
            End If
            StopWheelZoom()
            bPictureBoxDragging = False
            in_meansure = False
            operate = "null"
            has_record = True
            TS_Lines.Checked = False
            TS_Size.Checked = False
            ToolStripStatusLabel1.Text = "Drag points or double-click a line to insert. Enter applies and exits."
        End If
        Picture.Invalidate()
    End Sub

    Private Sub EndPointEditing()
        If editPointsButton.Checked Then editPointsButton.Checked = False
    End Sub

    Private Sub EditSelectionChanged(sender As Object, e As EventArgs)
        CancelPointDrag()
        selectedEditPoint = -1
        pointUndo.Clear()
        Picture.Invalidate()
    End Sub

    Private Function SelectedEditId() As Integer
        If Not EditingPoints OrElse EditList.SelectedIndices.Count <> 1 Then Return 0
        Dim id = EditList.SelectedIndices(0) + 1
        If id > data_count Then Return 0
        Return id
    End Function

    Private Function ArmPoints(group As my_points, arm As Integer) As Point()
        Return If(arm = 1, group.points_group_1, group.points_group_2)
    End Function

    Private Function ArmCount(group As my_points, arm As Integer) As Integer
        Return If(arm = 1, group.points_count_1, group.points_count_2)
    End Function

    Private Function IsEditableArm(group As my_points, arm As Integer) As Boolean
        If mode_type = 0 AndAlso arm <> 1 Then Return False
        Return If(arm = 1, group.points_type_1, group.points_type_2) = 0 AndAlso ArmCount(group, arm) >= 1
    End Function

    Private Function CapturePointEdit(id As Integer, arm As Integer) As PointEditSnapshot
        Dim group = DirectCast(points_group(id), my_points)
        Dim points = ArmPoints(group, arm)
        Dim count = ArmCount(group, arm)
        Dim value As Single = CSng(If(arm = 1, group.points_value_1, group.points_value_2))
        Dim pixels = PolylineLength(points, count)
        Return New PointEditSnapshot With {
            .Group = group, .Arm = arm, .Points = DirectCast(points.Clone(), Point()),
            .Count = count, .Value = value, .HistoryPoint = his_point(id),
            .Scale = If(pixels > 0, value / pixels, current_scale)}
    End Function

    Private Function PolylineLength(points As Point(), count As Integer) As Double
        Dim length As Double = 0
        For i = 1 To count
            Dim dx As Double = points(i).X - points(i - 1).X
            Dim dy As Double = points(i).Y - points(i - 1).Y
            length += Math.Sqrt(dx * dx + dy * dy)
        Next
        Return length
    End Function

    Private Function FindEditPoint(group As my_points, position As Point) As Integer
        Dim nearest As Double = 9 * 9
        Dim found As Integer = -1
        For arm = 1 To 2
            If Not IsEditableArm(group, arm) Then Continue For
            Dim points = ArmPoints(group, arm)
            For i = 0 To ArmCount(group, arm)
                Dim dx = position.X - points(i).X * CDbl(zoom_radio)
                Dim dy = position.Y - points(i).Y * CDbl(zoom_radio)
                Dim distance = dx * dx + dy * dy
                If distance <= nearest Then
                    nearest = distance
                    selectedEditArm = arm
                    found = i
                End If
            Next
        Next
        Return found
    End Function

    Private Function EditPointsMouseDown(e As MouseEventArgs) As Boolean
        If Not EditingPoints OrElse e.Button = MouseButtons.Middle Then Return False
        If e.Button <> MouseButtons.Left Then Return True
        Dim id = SelectedEditId()
        If id = 0 Then Return True
        selectedEditPoint = FindEditPoint(DirectCast(points_group(id), my_points), e.Location)
        If selectedEditPoint >= 0 AndAlso e.Clicks = 1 Then
            StopWheelZoom()
            dragSnapshot = CapturePointEdit(id, selectedEditArm)
            Picture.Capture = True
        End If
        Picture.Invalidate()
        Return True
    End Function

    Private Function EditPointsMouseMove(e As MouseEventArgs) As Boolean
        If Not EditingPoints OrElse bPictureBoxDragging Then Return False
        If dragSnapshot IsNot Nothing Then
            Dim maxX = Math.Max(0, CInt(Picture.ImageWidth / zoom_radio) - 1)
            Dim maxY = Math.Max(0, CInt(Picture.ImageHeight / zoom_radio) - 1)
            ArmPoints(dragSnapshot.Group, dragSnapshot.Arm)(selectedEditPoint) =
                New Point(Math.Clamp(CInt(e.X / zoom_radio), 0, maxX),
                          Math.Clamp(CInt(e.Y / zoom_radio), 0, maxY))
            Picture.Invalidate()
        End If
        Return True
    End Function

    Private Function EditPointsMouseUp(e As MouseEventArgs) As Boolean
        If Not EditingPoints OrElse e.Button = MouseButtons.Middle Then Return False
        FinishPointDrag()
        Return True
    End Function

    Private Sub FinishPointDrag()
        If dragSnapshot Is Nothing Then Return
        Dim snapshot = dragSnapshot
        dragSnapshot = Nothing
        Picture.Capture = False
        If ArmPoints(snapshot.Group, snapshot.Arm)(selectedEditPoint) <> snapshot.Points(selectedEditPoint) Then
            CommitPointEdit(snapshot)
        End If
    End Sub

    Private Sub EditCaptureChanged(sender As Object, e As EventArgs)
        If Not Picture.Capture Then CancelPointDrag()
    End Sub

    Private Sub CancelPointDrag()
        If dragSnapshot Is Nothing Then Return
        Dim snapshot = dragSnapshot
        dragSnapshot = Nothing
        Array.Copy(snapshot.Points, ArmPoints(snapshot.Group, snapshot.Arm), snapshot.Points.Length)
        Picture.Capture = False
        Picture.Invalidate()
    End Sub

    Private Sub InsertEditablePoint(e As MouseEventArgs)
        If e.Button <> MouseButtons.Left Then Return
        CancelPointDrag()
        Dim id = SelectedEditId()
        If id = 0 Then Return
        Dim group = DirectCast(points_group(id), my_points)
        If FindEditPoint(group, e.Location) >= 0 Then Return
        Dim bestDistance As Double = 9 * 9
        Dim insertAt As Integer = -1
        Dim insertArm As Integer = 0
        Dim inserted As Point
        For arm = 1 To 2
            If Not IsEditableArm(group, arm) Then Continue For
            Dim points = ArmPoints(group, arm)
            Dim count = ArmCount(group, arm)
            If count >= points.Length - 1 Then Continue For
            For i = 0 To count - 1
                Dim ax = points(i).X * CDbl(zoom_radio)
                Dim ay = points(i).Y * CDbl(zoom_radio)
                Dim dx = (points(i + 1).X - points(i).X) * CDbl(zoom_radio)
                Dim dy = (points(i + 1).Y - points(i).Y) * CDbl(zoom_radio)
                Dim squaredLength = dx * dx + dy * dy
                If squaredLength = 0 Then Continue For
                Dim fraction = Math.Clamp(((e.X - ax) * dx + (e.Y - ay) * dy) / squaredLength, 0.0, 1.0)
                Dim x = ax + fraction * dx
                Dim y = ay + fraction * dy
                Dim distance = (e.X - x) ^ 2 + (e.Y - y) ^ 2
                If distance <= bestDistance Then
                    bestDistance = distance
                    insertAt = i + 1
                    insertArm = arm
                    inserted = New Point(CInt(x / zoom_radio), CInt(y / zoom_radio))
                End If
            Next
        Next
        If insertAt < 0 Then Return
        Dim snapshot = CapturePointEdit(id, insertArm)
        Dim target = ArmPoints(group, insertArm)
        Array.Copy(target, insertAt, target, insertAt + 1, snapshot.Count - insertAt + 1)
        target(insertAt) = inserted
        SetArmCount(group, insertArm, snapshot.Count + 1)
        selectedEditArm = insertArm
        selectedEditPoint = insertAt
        CommitPointEdit(snapshot)
    End Sub

    Private Sub SetArmCount(group As my_points, arm As Integer, count As Integer)
        If arm = 1 Then
            group.points_count_1 = count
        Else
            group.points_count_2 = count
        End If
    End Sub

    Protected Overrides Function ProcessCmdKey(ByRef message As Message, keyData As Keys) As Boolean
        If EditingPoints Then
            Select Case keyData
                Case Keys.Enter
                    FinishPointDrag()
                    EndPointEditing()
                    ToolStripStatusLabel1.Text = "Point edits applied"
                    Return True
                Case Keys.Escape
                    CancelPointDrag()
                    Return True
                Case Keys.Delete
                    DeleteEditablePoint()
                    Return True
                Case Keys.Control Or Keys.Z
                    CancelPointDrag()
                    If pointUndo.Count > 0 Then RestorePointEdit(pointUndo.Pop())
                    Return True
            End Select
        End If
        Return MyBase.ProcessCmdKey(message, keyData)
    End Function

    Private Sub DeleteEditablePoint()
        CancelPointDrag()
        Dim id = SelectedEditId()
        If id = 0 OrElse selectedEditPoint < 0 Then Return
        Dim group = DirectCast(points_group(id), my_points)
        Dim count = ArmCount(group, selectedEditArm)
        If Not IsEditableArm(group, selectedEditArm) Then Return
        Dim snapshot = CapturePointEdit(id, selectedEditArm)
        Dim target = ArmPoints(group, selectedEditArm)
        If count = 1 Then
            Array.Clear(target, 0, count + 1)
            SetArmCount(group, selectedEditArm, 0)
            ToolStripStatusLabel1.Text = If(mode_type = 0, "Line removed. Ctrl+Z restores it.", "Arm removed. Ctrl+Z restores it.")
        Else
            Array.Copy(target, selectedEditPoint + 1, target, selectedEditPoint, count - selectedEditPoint)
            SetArmCount(group, selectedEditArm, count - 1)
        End If
        selectedEditPoint = -1
        CommitPointEdit(snapshot)
    End Sub

    Private Function FindGroupId(group As my_points) As Integer
        For id = 1 To data_count
            If points_group(id) Is group Then Return id
        Next
        Return 0
    End Function

    Private Sub CommitPointEdit(snapshot As PointEditSnapshot)
        Dim id = FindGroupId(snapshot.Group)
        If id = 0 Then Return
        Dim group = snapshot.Group
        Dim value = CSng(PolylineLength(ArmPoints(group, snapshot.Arm), ArmCount(group, snapshot.Arm)) * snapshot.Scale)
        If snapshot.Arm = 1 Then
            group.points_value_1 = value
        Else
            group.points_value_2 = value
        End If
        Dim count = ArmCount(group, snapshot.Arm)
        If count = 0 Then
            Dim otherArm = 3 - snapshot.Arm
            Dim otherCount = ArmCount(group, otherArm)
            his_point(id) = If(otherCount > 0, ArmPoints(group, otherArm)(otherCount), Point.Empty)
        ElseIf his_point(id) = snapshot.Points(snapshot.Count) Then
            his_point(id) = ArmPoints(group, snapshot.Arm)(count)
        End If
        pointUndo.Push(snapshot)
        UpdateEditedResults(id)
    End Sub

    Private Sub RestorePointEdit(snapshot As PointEditSnapshot)
        Dim id = FindGroupId(snapshot.Group)
        If id = 0 Then
            pointUndo.Clear()
            Return
        End If
        Array.Copy(snapshot.Points, ArmPoints(snapshot.Group, snapshot.Arm), snapshot.Points.Length)
        SetArmCount(snapshot.Group, snapshot.Arm, snapshot.Count)
        If snapshot.Arm = 1 Then
            snapshot.Group.points_value_1 = snapshot.Value
        Else
            snapshot.Group.points_value_2 = snapshot.Value
        End If
        his_point(id) = snapshot.HistoryPoint
        selectedEditPoint = -1
        UpdateEditedResults(id)
    End Sub

    Private Sub UpdateEditedResults(id As Integer)
        Dim group = DirectCast(points_group(id), my_points)
        If mode_type = 0 Then
            Dim row = ListView2.Items(id - 1)
            Dim count = If(group.points_count_1 > 0, group.points_count_1 + 1, 0)
            Dim coordinates As New System.Text.StringBuilder()
            For i As Integer = 0 To count - 1
                Dim point = group.points_group_1(i)
                coordinates.Append(point.X).Append("_"c).Append(point.Y).Append(";"c)
                line_point(i) = New Point(CInt(point.X * zoom_radio), CInt(point.Y * zoom_radio))
            Next
            node_count = count - 1
            last_count = node_count
            last_type = 0
            row.SubItems(1).Text = CSng(group.points_value_1).ToString()
            row.SubItems(2).Text = "lines"
            row.SubItems(3).Text = count.ToString()
            row.SubItems(4).Text = coordinates.ToString()
            TextBox4.Text = row.SubItems(1).Text
            has_record = True
            Picture.Invalidate()
            Return
        End If
        Dim first = CSng(group.points_value_1)
        Dim second = group.points_value_2
        Dim hasFirst = group.points_count_1 >= 1 OrElse first > 0
        Dim hasSecond = group.points_count_2 >= 1 OrElse second > 0
        If hasFirst AndAlso hasSecond Then
            longarm(id) = Math.Max(first, second)
            shortarm(id) = Math.Min(first, second)
        Else
            longarm(id) = If(hasFirst, first, -1F)
            shortarm(id) = If(hasSecond, second, -1F)
        End If
        ListView1.Items(id - 1).SubItems(1).Text = If(longarm(id) >= 0, longarm(id).ToString(), "")
        ListView1.Items(id - 1).SubItems(2).Text = If(shortarm(id) >= 0, shortarm(id).ToString(), "")
        TextBox2.Text = If(hasFirst, first.ToString(), "")
        TextBox3.Text = If(hasSecond, second.ToString(), "")
        has_record = True
        Dim complete As Boolean = True
        sumarm = 0
        summod = 0
        For i = 1 To data_count
            sumarm += longarm(i) + shortarm(i)
            If shortarm(i) > 0.1 Then summod += longarm(i) / shortarm(i)
            complete = complete AndAlso longarm(i) >= 0 AndAlso shortarm(i) >= 0
        Next
        If complete AndAlso data_count - bchrom >= 2 AndAlso times > 0 _
            AndAlso (data_count - bchrom) Mod times = 0 Then
            info()
            Analysisform.Invalidate()
        Else
            Analysisform.RichTextBox1.Clear()
        End If
        Picture.Invalidate()
    End Sub

    Private Sub DrawEditablePoints(graphics As Graphics)
        Dim id = SelectedEditId()
        If id = 0 Then Return
        Dim group = DirectCast(points_group(id), my_points)
        Using outline As New Pen(Color.Black, 1)
            For arm = 1 To 2
                If Not IsEditableArm(group, arm) Then Continue For
                Dim points = ArmPoints(group, arm)
                For i = 0 To ArmCount(group, arm)
                    Dim marker As New RectangleF(points(i).X * zoom_radio - 5, points(i).Y * zoom_radio - 5, 10, 10)
                    graphics.FillRectangle(If(arm = selectedEditArm AndAlso i = selectedEditPoint, Brushes.Yellow, Brushes.White), marker)
                    graphics.DrawRectangle(outline, marker.X, marker.Y, marker.Width, marker.Height)
                Next
            Next
        End Using
    End Sub
End Class
