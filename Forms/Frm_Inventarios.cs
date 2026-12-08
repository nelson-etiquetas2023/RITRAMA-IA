using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ClosedXML.Excel;
using Ritrama2025.Core;
using Ritrama2025.Forms.Otros;
using Ritrama2025.Helpers;
using Ritrama2025.LabelSdk;
using Ritrama2025.Models;
using Ritrama2025.Services.CommonService;
using Ritrama2025.Services.ExportData;
using Ritrama2025.Services.InventarioService;
using Ritrama2025.Services.ProduccionService;
using Ritrama2025.Services.ReportsService.ReportsService;

using Sunny.UI;
namespace Ritrama2025.Forms;

public partial class Frm_Inventarios : UIForm, IFormTemaClaro
{
    IInventarioService InventarioService { get; set; }
    IProduccionService ProduccionService { get; set; }
    IExportDataService ExportDataService { get; set; }
    IReportsService ReportService { get; set; }
    // Busqueda directa a SQL Server (sin carga masiva local): Dv/DvRollos solo
    // contienen el resultado de la ultima busqueda con el boton Buscar.
    private DataView Dv { get; set; } = new DataTable().DefaultView;
    private DataView DvRollos { get; set; } = new DataTable().DefaultView;
    List<int> IndexSelects { get; set; } = [];
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string PathFileName { get; set; } = null!;
    readonly List<ProductMAP> lista = [];
    readonly List<RolloCortado> listaRollos = [];
    readonly List<Product> ListaProductsNotFound = [];

    // El modulo esta disenado para 1026 px. El panel contenedor evita que el
    // contenido se estire hasta el ancho de una pantalla grande y, cuando la
    // ventana es mas angosta, mantiene los grupos de opciones dentro del area
    // visible.
    private const int AnchoDisenoModulo = 1026;
    private const int AnchoBaseCargaInventario = 999;
    private const int AltoBaseCargaInventario = 621;
    private Panel? panelContenedorModulo;
    private bool ajustandoLayoutModulo;

    /// <summary>
    /// Registro de formularios abiertos. Se usa para avisar al catalogo de
    /// Productos de que este modulo acaba de crear productos nuevos.
    /// </summary>
    private readonly FormManager? _formManager;

    public Frm_Inventarios(IInventarioService inventarioService, IProduccionService produccionService, IExportDataService exportDataService, IReportsService reportService, FormManager? formManager)
    {
        InventarioService = inventarioService;
        ProduccionService = produccionService;
        ExportDataService = exportDataService;
        ReportService = reportService;
        _formManager = formManager;
        InitializeComponent();
        Text = "Inventario";
        ConfigurarAnclajeCargaInventario();
        CrearContenedorModulo();
        TabPages_Inventario.SelectedIndexChanged += (_, _) => AjustarContenidoPestanas();

        // NOTE: runtime UI overrides removed so designer settings prevail.
        // The original code configured Sunny.UI style manager, set runtime colors and
        // attached custom draw/renderer logic here. Those runtime modifications
        // have been intentionally disabled so the Designer configuration is used
        // without being overwritten at runtime.

        // Si necesitas reaplicar programáticamente el tema, llama a ReaplicarTema() manualmente.
    }

        private void ConfigurarAnclajeCargaInventario()
        {
            foreach (Control control in groupBox1.Controls)
            {
                control.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            }
        }

        /// <summary>
    /// Coloca la barra de titulo, la barra de herramientas y las pestanas dentro
    /// de un panel alineado a la izquierda, cuyo ancho maximo es el del formulario
    /// de diseno. Asi el modulo no se estira hasta el borde de la pantalla y los
    /// grupos de opciones quedan dentro del area visible.
    /// </summary>
    private void CrearContenedorModulo()
    {
        panelContenedorModulo = new Panel
        {
            Name = "panelContenedorModulo",
            BackColor = Color.FromArgb(240, 250, 230),
            TabStop = false
        };

        SuspendLayout();
        panelContenedorModulo.SuspendLayout();

        Controls.Remove(PANEL_TITULO);
        Controls.Remove(barra_herramientas);
        Controls.Remove(TabPages_Inventario);

        PANEL_TITULO.Dock = DockStyle.None;
        PANEL_TITULO.Anchor = AnchorStyles.None;
        barra_herramientas.Dock = DockStyle.None;
        barra_herramientas.Anchor = AnchorStyles.None;
        TabPages_Inventario.Dock = DockStyle.None;
        TabPages_Inventario.Anchor = AnchorStyles.None;

        panelContenedorModulo.Controls.Add(TabPages_Inventario);
        panelContenedorModulo.Controls.Add(barra_herramientas);
        panelContenedorModulo.Controls.Add(PANEL_TITULO);

        Controls.Add(panelContenedorModulo);
        panelContenedorModulo.BringToFront();

        panelContenedorModulo.ResumeLayout(false);
        panelContenedorModulo.PerformLayout();

        Resize += (_, _) => AjustarLayoutModulo();
        AjustarLayoutModulo();

        ResumeLayout(true);
    }

    private void AjustarLayoutModulo()
    {
        if (panelContenedorModulo is null || ajustandoLayoutModulo)
        {
            return;
        }

        ajustandoLayoutModulo = true;
        try
        {
            int anchoFormulario = Math.Max(0, ClientSize.Width);
            int altoFormulario = Math.Max(0, ClientSize.Height);
            int ancho = Math.Min(AnchoDisenoModulo, anchoFormulario);

            panelContenedorModulo.SetBounds(0, 0, ancho, altoFormulario);
            AjustarControlesContenedor();
            AjustarContenidoPestanas();
        }
        finally
        {
            ajustandoLayoutModulo = false;
        }
    }

    private void AjustarControlesContenedor()
    {
        if (panelContenedorModulo is null)
        {
            return;
        }

        int ancho = panelContenedorModulo.ClientSize.Width;
        int alto = panelContenedorModulo.ClientSize.Height;

        PANEL_TITULO.SetBounds(0, 0, ancho, PANEL_TITULO.Height);
        barra_herramientas.SetBounds(0, PANEL_TITULO.Bottom, ancho, barra_herramientas.Height);

        int altoPestanas = Math.Max(0, alto - barra_herramientas.Bottom);
        TabPages_Inventario.SetBounds(0, barra_herramientas.Bottom, ancho, altoPestanas);

        PANEL_TITULO.BringToFront();
        barra_herramientas.BringToFront();
    }

    private void AjustarContenidoPestanas()
    {
        if (TabPages_Inventario.TabPages.Count == 0)
        {
            return;
        }

        int anchoPagina = TabPages_Inventario.ClientSize.Width;
        if (anchoPagina <= 0)
        {
            anchoPagina = panelContenedorModulo?.ClientSize.Width ?? AnchoDisenoModulo;
        }

        AjustarPaginas(anchoPagina);

        // La barra vertical de AutoScroll reduce el ancho util de la pagina.
        // Se vuelve a ajustar con el ancho real para no dejar un scroll
        // horizontal de dos o tres pixeles.
        TabPage? seleccionada = TabPages_Inventario.SelectedTab;
        if (seleccionada is null)
        {
            return;
        }

        seleccionada.PerformLayout();
        int anchoReal = seleccionada.ClientSize.Width;
        if (anchoReal > 200 && anchoReal < anchoPagina)
        {
            AjustarPaginas(anchoReal);
            seleccionada.PerformLayout();
        }
    }

    private void AjustarPaginas(int anchoPagina)
    {
        AjustarPaginaMaster(anchoPagina);
        AjustarPaginaRollosCortados(anchoPagina);
        AjustarPaginaCargarInventario(anchoPagina);
        AjustarPaginaNotificaciones(anchoPagina);
    }

    private void AjustarPaginaMaster(int anchoPagina)
    {
        GridMaster.Width = Math.Max(300, anchoPagina - GridMaster.Left - 29);
        panel_loading.Left = Math.Max(GridMaster.Left, GridMaster.Right - panel_loading.Width - 20);

        int izquierdaTitulo = anchoPagina - 14 - label11.Width;
        bool cabeTitulo = izquierdaTitulo >= btn_buscar.Right + 8;
        label11.Visible = cabeTitulo;
        pictureBox1.Visible = cabeTitulo;

        if (cabeTitulo)
        {
            label11.Left = izquierdaTitulo;
            pictureBox1.Left = Math.Max(btn_buscar.Right + 8, izquierdaTitulo - pictureBox1.Width - 6);
        }
        else
        {
            // Al ocultarlos tambien se sacan del area de scroll horizontal.
            label11.Left = 0;
            pictureBox1.Left = 0;
        }

        COUNT_ROWS.Left = Math.Min(533,
            Math.Max(0, anchoPagina - 14 - COUNT_ROWS.Width));
    }

    private void AjustarPaginaRollosCortados(int anchoPagina)
    {
        const int margenDerecho = 24;

        GridRollosCortados.Width = Math.Max(300, anchoPagina - GridRollosCortados.Left - margenDerecho);

        bto_limpiar_cor.Left = Math.Max(GridRollosCortados.Left,
            anchoPagina - margenDerecho - bto_limpiar_cor.Width);
        bot_buscar_cor.Left = Math.Max(GridRollosCortados.Left,
            bto_limpiar_cor.Left - 12 - bot_buscar_cor.Width);
        txt_buscar_cor.Width = Math.Max(150,
            bot_buscar_cor.Left - 12 - txt_buscar_cor.Left);

        COUNTER_ROLLOS.Left = Math.Max(0, anchoPagina - margenDerecho - COUNTER_ROLLOS.Width);
        pictureBox4.Left = Math.Max(0, COUNTER_ROLLOS.Left - 3 - pictureBox4.Width);
    }

    private void AjustarPaginaCargarInventario(int anchoPagina)
    {
        const int margenDerecho = 25;

        int ancho = Math.Max(400, anchoPagina - groupBox1.Left - 15);
        groupBox1.Width = ancho;

        Grid_Items.Width = Math.Max(300, ancho - Grid_Items.Left - margenDerecho);
        txt_log_notifications.Width = Math.Max(300,
            ancho - txt_log_notifications.Left - margenDerecho);
        panel_loading_carga.Left = groupBox1.Left
            + Math.Max(0, (ancho - panel_loading_carga.Width) / 2);

        int anchoVentana = panelContenedorModulo?.ClientSize.Width ?? anchoPagina;
        bool reubicar = ancho < AnchoBaseCargaInventario
            || anchoVentana < AnchoDisenoModulo;
        if (reubicar)
        {
            // En una ventana angosta la columna de botones no cabe al lado de
            // "Inicializar Tabla". Las validaciones y acciones pasan debajo de
            // los datos para conservar un orden vertical sin superposiciones.
            groupBox8.Left = 11;
            int finDatos = Math.Max(groupBox7.Bottom,
                Math.Max(txt_fileName.Bottom, Math.Max(txt_filePath.Bottom, txt_warning.Bottom)));
            groupBox8.Top = finDatos + 12;

            txt_log_notifications.Left = 20;
            txt_log_notifications.Top = groupBox8.Bottom + 12;

            btn_load_data.Location = new Point(11, txt_log_notifications.Bottom + 12);
            btn_saveDatabase.Location = new Point(11, btn_load_data.Bottom + 8);
            btn_clearGrid.Location = new Point(11, btn_saveDatabase.Bottom + 8);
        }
        else
        {
            // En el ancho de diseno las validaciones quedan a la derecha del
            // filtro y las notificaciones debajo de ambas, sin invadir la grilla.
            groupBox8.Left = ancho - margenDerecho - groupBox8.Width;
            groupBox8.Top = Grid_Items.Bottom + 8;

            txt_log_notifications.Left = 20;
            txt_log_notifications.Top = Math.Max(groupBox7.Bottom, groupBox8.Bottom) + 10;

            btn_load_data.Location = new Point(
                ancho - margenDerecho - btn_load_data.Width, 35);
            btn_saveDatabase.Location = new Point(
                ancho - margenDerecho - btn_saveDatabase.Width, 93);
            btn_clearGrid.Location = new Point(
                ancho - margenDerecho - btn_clearGrid.Width, 151);
        }

        // El groupbox crece para que el ultimo control (notificaciones en ancho
        // normal, botones en ancho angosto) quede dentro y la pagina solo tenga
        // que desplazarse en vertical.
        groupBox1.Height = Math.Max(AltoBaseCargaInventario,
            Math.Max(txt_log_notifications.Bottom, btn_clearGrid.Bottom) + 14);
    }

    private void AjustarPaginaNotificaciones(int anchoPagina)
    {
        int izquierda = Math.Max(0, (anchoPagina - ComboPrinters.Width) / 2);
        ComboPrinters.Left = izquierda;
        label13.Left = izquierda;
    }

    // IFormTemaClaro: reaplica el verde para pisar el UIStyleManager global del Main.
    public void ReaplicarTema() => AplicarTemaVerde();

    private static void AplicarTemaVerde()
    {
        // No-op: quitar estilos aplicados en tiempo de ejecución para respetar el Designer
        return;
    }

    // Se eliminó el paint con degradado. La barra de título usa ahora un color sólido.

    private void TabPages_Inventario_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (sender is not UITabControl tc)
        {
            return;
        }

        Graphics g = e.Graphics;

        TabPage tab = tc.TabPages[e.Index];
        Rectangle tabRect = e.Bounds;

        // Dibujar pestaña con esquinas redondeadas
        int radius = 12; // radio de redondeo
        using GraphicsPath path = new System.Drawing.Drawing2D.GraphicsPath();
        Rectangle rect = new Rectangle(tabRect.Left + 2, tabRect.Top + 4, tabRect.Width - 4, tabRect.Height - 8);
        path.AddArc(rect.X, rect.Y, radius * 2, radius * 2, 180, 90);
        path.AddArc(rect.Right - radius * 2, rect.Y, radius * 2, radius * 2, 270, 90);
        path.AddArc(rect.Right - radius * 2, rect.Bottom - radius * 2, radius * 2, radius * 2, 0, 90);
        path.AddArc(rect.X, rect.Bottom - radius * 2, radius * 2, radius * 2, 90, 90);
        path.CloseFigure();
        // determinar si está seleccionada
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        // fondo de la pestaña
        Color bg = selected ? (PANEL_TITULO?.BackColor ?? Color.FromArgb(110, 190, 40)) : Color.Transparent;
        using (SolidBrush brushBg = new SolidBrush(bg))
        {
            g.FillPath(brushBg, path);
        }

        // Dibujar borde sutil
        using (Pen pen = new Pen(Color.FromArgb(200, 200, 200), 1))
        {
            g.DrawPath(pen, path);
        }

        // No rellenar todo el fondo: dejar transparente y pintar sólo indicador para el seleccionado

        // dibujar icono si existe
        int imgIndex = tab.ImageIndex;
        int iconSize = imageList1?.ImageSize.Width ?? 0;
        int padding = 14; // más espacio alrededor del icono
        int iconX = tabRect.Left + padding;
        int iconY = tabRect.Top + (tabRect.Height - iconSize) / 2;
        if (imageList1 != null && imgIndex >= 0 && imgIndex < imageList1.Images.Count)
        {
            // dibujar icono un poco más grande centrado verticalmente
            imageList1.Draw(g, iconX, iconY, imgIndex);
        }

        // texto centrado verticalmente y alineado a la derecha del icono
        int textX = iconX + (iconSize > 0 ? iconSize + 16 : padding);
        Rectangle textRect = new Rectangle(textX, tabRect.Top, tabRect.Width - (textX - tabRect.Left) - padding, tabRect.Height);
        using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
        using (Font headerFont = new Font(tc.Font.FontFamily, tc.Font.Size, FontStyle.Bold))
        using (SolidBrush fore = new SolidBrush(selected ? Color.White : Color.FromArgb(48, 48, 48)))
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.DrawString(tab.Text, headerFont, fore, textRect, sf);
        }

        // indicador inferior verde cuando está seleccionado (en lugar de fondo completo)
        if (selected)
        {
            int barHeight = 6;
            Rectangle barRect = new Rectangle(tabRect.Left + 8, tabRect.Bottom - barHeight - 6, tabRect.Width - 16, barHeight);
            // Usar color del diseñador para el indicador en lugar del tema aplicado en tiempo de ejecución
            Color indicador = (PANEL_TITULO != null) ? PANEL_TITULO.BackColor : Color.FromArgb(110, 190, 40);
            using var barBrush = new SolidBrush(indicador);
            g.FillRectangle(barBrush, barRect);
        }
    }

    // Aplica una Region redondeada a un control para darle borde redondeado.
    private static void RedondearControl(Control c, int radio)
    {
        if (c == null || c.Width <= 0 || c.Height <= 0)
        {
            return;
        }

        using GraphicsPath path = new System.Drawing.Drawing2D.GraphicsPath();
        int d = radio * 2;
        path.AddArc(c.ClientRectangle.X, c.ClientRectangle.Y, d, d, 180, 90);
        path.AddArc(c.ClientRectangle.Right - d, c.ClientRectangle.Y, d, d, 270, 90);
        path.AddArc(c.ClientRectangle.Right - d, c.ClientRectangle.Bottom - d, d, d, 0, 90);
        path.AddArc(c.ClientRectangle.X, c.ClientRectangle.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        c.Region = new Region(path);
    }

    // Igual que el grid "detalle de rollos cortados" de la OC (grid_items):
    // fuente Microsoft Sans Serif 12F, fondo blanco, filas alternas verde claro,
    // encabezados y seleccion en verde.
    private static void AplicarEstilosGrid(DataGridView? g)
    {
        // No-op: evitar aplicar estilos en tiempo de ejecución. Dejar que el Designer controle apariencia.
        return;
    }

    private void Frm_Inventarios_Load(object sender, EventArgs e)
    {
        if (TopLevel)
        {
            StartPosition = FormStartPosition.Manual;
            Location = new System.Drawing.Point(155, 45);
        }
        DefColumnsSheetExcel();
        BindingMasterGrid();
        // Painting de la columna "% Disponible" como barra de progreso visual.
        GridMaster.CellPainting += GridMaster_CellPainting;
        DefColumnsGridRollosCortados();

        ComboPrinters.Items.Clear();
        foreach (string impresora in PrinterSettings.InstalledPrinters)
        {
            ComboPrinters.Items.Add(impresora);
        }

        // AplicarTemaVerde() convertido a no-op; evitar cambios en tiempo de ejecución.
        // Se eliminó el ajuste de docking en tiempo de ejecución para respetar el Designer.

        // Sin carga inicial: los grids se llenan solo con el boton Buscar
        // (consulta directa a SQL Server con los filtros).
        GridMaster.DataSource = Dv;
        GridRollosCortados.DataSource = DvRollos;
        ContarRegistros();
        ContarRegistrosRollos();
        // Ajustar ancho de las pestañas para que queden menos anchas y alineadas
        try
        {
            int gridWidth = (GridMaster?.Width > 0) ? GridMaster.Width : 800;
            // queremos pestañas más estrechas; limitar entre 120 y 220 px y basarlo en el grid
            int desiredTabWidth = Math.Max(120, Math.Min(220, gridWidth - 800 > 0 ? 220 : 200));
            TabPages_Inventario.ItemSize = new Size(desiredTabWidth, TabPages_Inventario.ItemSize.Height);
            TabPages_Inventario.Padding = new Point(8, TabPages_Inventario.Padding.Y);
        }
        catch
        {
            // ignore en diseño
        }
        // No forzamos Z-order adicional en runtime; el diseñador controla el layout.
        AjustarLayoutModulo();
    }
    private void Toggleloading(bool isLoading)
    {
        panel_loading.Visible = isLoading;
        panel_loading.BringToFront();
        bot_buscar_cor.Enabled = !isLoading;
    }

    /// <summary>
    /// Cartel de "cargando" de la pestana Cargar Inventario. Va aparte del
    /// Toggleloading de la pestana Master porque el usuario esta en esta
    /// pestana cuando guarda, y alli es donde tiene que verse el cartel.
    /// </summary>
    private void ToggleloadingCarga(bool isLoading)
    {
        panel_loading_carga.Visible = isLoading;
        panel_loading_carga.BringToFront();
        btn_saveDatabase.Enabled = !isLoading;
        btn_load_data.Enabled = !isLoading;
    }

    private List<Roll_Details> CreateListaRollosCortados()
    {
        List<Roll_Details> lista = [];
        for (int i = 0; i <= GridRollosCortados.Rows.Count - 1; i++)
        {
            Roll_Details rollo = new()
            {
                ItemNo = i + 1,
                Product_id = GridRollosCortados.Rows[i].Cells["product_id"].Value?.ToString() ?? string.Empty,
                Product_name = GridRollosCortados.Rows[i].Cells["product_name"].Value?.ToString() ?? string.Empty,
                Unique_code = GridRollosCortados.Rows[i].Cells["unique_code"].Value?.ToString() ?? string.Empty,
                Width = Convert.ToDecimal(GridRollosCortados.Rows[i].Cells["width"].Value),
                Large = Convert.ToDecimal(GridRollosCortados.Rows[i].Cells["lenght"].Value),
                Msi = Convert.ToDecimal(GridRollosCortados.Rows[i].Cells["msi"].Value),
                Roll_id = GridRollosCortados.Rows[i].Cells["roll_id"].Value?.ToString() ?? string.Empty,
                Numero_Orden = GridRollosCortados.Rows[i].Cells["numero"].Value?.ToString() ?? string.Empty,
                Splice = Convert.ToInt16(GridRollosCortados.Rows[i].Cells["splice"].Value),
                Status = GridRollosCortados.Rows[i].Cells["status"].Value?.ToString() ?? string.Empty,
                Ubic = GridRollosCortados.Rows[i].Cells["ubic"].Value?.ToString() ?? string.Empty,
                Code_Person = GridRollosCortados.Rows[i].Cells["code_person"].Value?.ToString() ?? string.Empty,
            };
            lista.Add(rollo);
        }
        return lista;
    }

    private List<ProductMAP> CreateListaMasterRolls()
    {
        List<ProductMAP> lista = [];
        for (int i = 0; i <= GridMaster.Rows.Count - 1; i++)
        {
            ProductMAP master = new()
            {
                ItemNo = i + 1,
                Product_Id = GridMaster.Rows[i].Cells["product_id"].Value?.ToString() ?? string.Empty,
                Product_Name = GridMaster.Rows[i].Cells["product_name"].Value?.ToString() ?? string.Empty,
                Rollid = GridMaster.Rows[i].Cells["roll_id"].Value?.ToString() ?? string.Empty,
                Width = Convert.ToDouble(GridMaster.Rows[i].Cells["width"].Value),
                Length = Convert.ToDouble(GridMaster.Rows[i].Cells["length"].Value),
                Length_Consumido = Convert.ToDouble(GridMaster.Rows[i].Cells["length_consumido"].Value),
                Length_Restante = Convert.ToDouble(GridMaster.Rows[i].Cells["length_restante"].Value),
                Estado = GridMaster.Rows[i].Cells["estado"].Value?.ToString() ?? string.Empty,
                //Msi = Convert.ToDouble(GridMaster.Rows[i].Cells["msi"].Value),
                //Ubic = GridMaster.Rows[i].Cells["ubic"].Value?.ToString() ?? string.Empty,
                //Cant = 1, // Assuming each row represents one roll
                //Recepcion = GridMaster.Rows[i].Cells["fecha"].Value?.ToString() ?? string.Empty,
                //Fecha_Fabricacion = Convert.ToDateTime(GridMaster.Rows[i].Cells["fecha_pro"].Value),
                //Fecha_Llegada = DateTime.Now, // Assuming current date for arrival
            };
            lista.Add(master);
        }
        return lista;
    }
    private void DefColumnsGridRollosCortados()
    {
        GridRollosCortados.AutoGenerateColumns = false;
        CommonService.ADD_COLUMN_GRID("product_id", 60, "Prod. Id", "product_id", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("product_name", 250, "Product Name", "product_name", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("unique_code", 60, "Unique Code", "unique_code", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("width", 60, "Width [Inch.]", "width", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("lenght", 60, "Lenght [Pies]", "large", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("msi", 60, "Msi", "msi", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("splice", 60, "Splice", "splice", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("roll_id", 80, "Roll-Id", "roll_id", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("code_person", 60, "Code Person.", "code_person", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("numero", 60, "Orden Corte", "numero", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("status", 60, "Status", "status", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("ubic", 80, "Ubicacion", "ubic", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("fecha", 80, "Creacion", "fecha", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("despacho", 80, "Doc. Despacho", "despacho", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("fecha_despacho", 80, "Fecha Despacho", "fecha_desPACHO", GridRollosCortados);
        CommonService.ADD_COLUMN_GRID("disponible", 80, "Disponible", "disponible", GridRollosCortados);
        //agregar la columna de images para el disponible del producto.
        DataGridViewImageColumn colEstado = new()
        {
            Name = "colEstado",
            HeaderText = "...",
            ImageLayout = DataGridViewImageCellLayout.Zoom,
            DisplayIndex = 0,
            Width = 16
        };
        GridRollosCortados.Columns.Add(colEstado);
    }
    private void BindingMasterGrid()
    {
        GridMaster.AutoGenerateColumns = false;
        CommonService.ADD_COLUMN_GRID("product_id", 80, "Prod. Id", "part_number", GridMaster);
        CommonService.ADD_COLUMN_GRID("product_name", 250, "Product Name", "product_name", GridMaster);
        CommonService.ADD_COLUMN_GRID("roll_id", 100, "Rollid", "roll_id", GridMaster);
        CommonService.ADD_COLUMN_GRID("width", 80, "Width", "width", GridMaster);
        CommonService.ADD_COLUMN_GRID("length", 80, "Length", "lenght", GridMaster);
        CommonService.ADD_COLUMN_GRID("length_consumido", 80, "Consumido", "largo_consumido", GridMaster);
        CommonService.ADD_COLUMN_GRID("length_restante", 80, "Restante", "largo_restante", GridMaster);
        // Columna visual "% Disponible": barra de progreso con color dinámico según porcentaje.
        // El rendering se hace en GridMaster_CellPainting con ProgressBarRenderer.
        CommonService.ADD_COLUMN_GRID("pct_disponible", 120, "% Disponible", "pct_disponible", GridMaster);
        CommonService.ADD_COLUMN_GRID("estado", 80, "Estado", "estado", GridMaster);
        CommonService.ADD_COLUMN_GRID("documento_oc", 120, "Documento OC", "documento_oc", GridMaster);
        CommonService.ADD_COLUMN_GRID("msi", 80, "Msi", "msi", GridMaster);
        CommonService.ADD_COLUMN_GRID("core", 80, "Core", "core", GridMaster);
        CommonService.ADD_COLUMN_GRID("fecha_pro", 100, "Produccion", "fecha_pro", GridMaster);
        CommonService.ADD_COLUMN_GRID("fecha_reg", 100, "Llegada", "fecha_reg", GridMaster);
        CommonService.ADD_COLUMN_GRID("splice", 80, "Splice", "splice", GridMaster);
        CommonService.ADD_COLUMN_GRID("ubic", 80, "Ubic. ", "ubicacion", GridMaster);
        CommonService.ADD_COLUMN_GRID("tipo_mov", 80, "Tipo", "tipo_mov", GridMaster);
        //Columna Check para seleccionar las filas a imprimnir.

        DataGridViewCheckBoxColumn colSelPrint = new()
        {
            HeaderText = "Sel.",
            ReadOnly = false,
            DisplayIndex = 0,
            Width = 30,
            Name = "colSelPrint"
        };
        GridMaster.Columns.Add(colSelPrint);


    }

    private void ContarRegistros()
    {
        COUNT_ROWS.Text = Dv.Count.ToString() + " Registros Encontrados." ?? "0 Registros Encontrados";
    }
    private void ContarRegistrosRollos()
    {
        COUNTER_ROLLOS.Text = DvRollos.Count.ToString() + " Registros Encontrados." ?? "0 Registros Encontrados";
    }
    private static void DefColumnsSheetExcel()
    {
        //llenar la lista de las columnas.
        //var columnas = new List<ColumnaType>()
        //{
        //    new() { Description = "Product Id   ", Index = 1, TipoValor = "string  " },
        //    new() { Description = "Product Name ", Index = 2, TipoValor = "string  " },
        //    new() { Description = "Width        ", Index = 3, TipoValor = "decimal " },
        //    new() { Description = "Length       ", Index = 4, TipoValor = "decimal " },
        //    new() { Description = "Msi          ", Index = 5, TipoValor = "decimal " }
        //};
    }
    private void Btn_load_sheet_Click(object sender, EventArgs e)
    {
        //validacion del tipo de producto
        if (!rad_master.Checked && !rad_graphics.Checked && !rad_rollos.Checked)
        {
            MessageBox.Show("Debe escoger el tipo de producto primero...");
            return;
        }
        //open dialog para seleccionar el archivo de excel
        OpenFileDialog dialog = new()
        {
            Filter = "Excel Files|*.xls;*.xlsx;*.xlsm",
            Title = "Select an Excel File"
        };
        dialog.ShowDialog();

        string filePath = dialog.FileName;
        string fileName = System.IO.Path.GetFileName(filePath);

        txt_file_name.Text = fileName;
        txt_file_path.Text = filePath;
    }
    private void Btn_import_excel_Click(object sender, EventArgs e)
    {
        Frm_Imports importData = new(InventarioService)
        {
            FileName = txt_file_name.Text,
            PathFileName = txt_file_path.Text
        };
        importData.ShowDialog();
    }

    private async void Btn_buscar_Click(object sender, EventArgs e)
    {
        // Preparar parámetros según radio seleccionado para pasar al servicio
        // (el botón Buscar en Inventario siempre busca en Master)
        string? rollidParam = null;
        string? productIdParam = null;
        string? productNameParam = null;
        string? ubicacionParam = null;
        string? estadoParam = null;

        // Aplicar filtro segun el radiobutton seleccionado (solo si hay texto de búsqueda)
        if (!string.IsNullOrWhiteSpace(txt_buscar.Text))
        {
            if (rad_rollid.Checked)
            {
                rollidParam = txt_buscar.Text?.Trim();
            }
            else if (rad_productid.Checked)
            {
                productIdParam = txt_buscar.Text?.Trim();
            }
            else if (rad_product_name.Checked)
            {
                productNameParam = txt_buscar.Text?.Trim();
            }
            else if (rad_ubication.Checked)
            {
                ubicacionParam = txt_buscar.Text?.Trim();
            }
        }
        // si el usuario tiene un radio seleccionado pero no escribió texto,
        // los parámetros permanecen en null y el servicio regresa todos los registros
        // si hay más radios para estado, añadir aquí

        DataTable? dt = await InventarioService.BuscarMasterInventario(
            rollid: rollidParam,
            productId: productIdParam,
            productName: productNameParam,
            ubicacion: ubicacionParam,
            estado: estadoParam
        );

        Dv = dt!.DefaultView;
        ContarRegistros();
        GridMaster.DataSource = Dv;
    }
    private void Btn_limpiar_filtros_Click(object sender, EventArgs e)
    {
        txt_buscar.Text = string.Empty;
        Dv.RowFilter = string.Empty;
        ContarRegistros();
    }

    private void Btn_DetailsConsumos_Click(object sender, EventArgs e)
    {
        Frm_DetailsConsumos frmDetails = new(ProduccionService)
        {
            Rollid = GridMaster.CurrentRow?.Cells["roll_id"].Value?.ToString() ?? string.Empty,
            Productid = GridMaster.CurrentRow?.Cells["product_id"].Value?.ToString() ?? string.Empty,
            Product_Name = GridMaster.CurrentRow?.Cells["product_name"].Value?.ToString() ?? string.Empty,
            Width_t = GridMaster.CurrentRow?.Cells["width"].Value!.ToString() ?? string.Empty,
            Length = GridMaster.CurrentRow?.Cells["length"].Value!.ToString() ?? string.Empty,
        };
        frmDetails.ShowDialog();
    }

    private async void Bot_Excel_Click(object sender, EventArgs e)
    {

        string activeTabtext = TabPages_Inventario.SelectedTab!.Text;

        if (activeTabtext == "Master")
        {
            if (GridMaster.Rows.Count == 0)
            {
                MessageBox.Show("Cargue los datos primero...");
                return;
            }
        }

        if (activeTabtext == "Rollos Cortados")
        {
            if (GridRollosCortados.Rows.Count == 0)
            {
                MessageBox.Show("Cargue los datos primero...");
                return;
            }
        }

        try
        {
            if (activeTabtext == "Master")
            {
                Toggleloading(true);
                List<ProductMAP> listaMasterRolls = CreateListaMasterRolls();
                await Task.Run(() =>
                {
                    ExportDataService.ExportToExcel<ProductMAP>(listaMasterRolls, "InventarioMaster.xlsx");
                });
            }

            if (activeTabtext == "Rollos Cortados")
            {
                Toggleloading(true);
                List<Roll_Details> listaRollosCortados = CreateListaRollosCortados();
                await Task.Run(() =>
                {
                    ExportDataService.ExportToExcel<Roll_Details>(listaRollosCortados, "Inventario_RollosCortados.xlsx");
                });
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Error al exportar: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Toggleloading(false);
        }
    }

    private void Bot_Txt_Click(object sender, EventArgs e)
    {

        string activeTabtext = TabPages_Inventario.SelectedTab!.Text;

        if (activeTabtext == "Master")
        {
            if (GridMaster.Rows.Count == 0)
            {
                MessageBox.Show("Cargue los datos primero...");
                return;
            }
            Toggleloading(true);
            try
            {
                DataRow[] listaMasters = [.. Dv.ToTable().AsEnumerable().Where(r => r.RowState != DataRowState.Deleted)];

                ExportFileTextFormat(listaMasters);
            }
            finally
            {
                Toggleloading(false);
            }
        }

        if (activeTabtext == "Rollos Cortados")
        {
            if (GridRollosCortados.Rows.Count == 0)
            {
                MessageBox.Show("Cargue los datos primero...");
                return;
            }
            Toggleloading(true);
            try
            {
                DataRow[] ListaRollos = [.. DvRollos.ToTable().AsEnumerable().Where(r => r.RowState != DataRowState.Deleted)];

                ExportFileTextFormat_Rollo_Cortado(ListaRollos);
            }
            finally
            {
                Toggleloading(false);
            }
        }



    }

    private static bool ExportFileTextFormat_Rollo_Cortado(DataRow[] listaCortados)
    {
        try
        {
            string folderPath = System.IO.Path.Combine(Application.StartupPath, "Archivos");
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }
            string filePath = System.IO.Path.Combine(folderPath, "IRolloCortado.txt");
            using (StreamWriter sr = new(filePath))
            {
                foreach (DataRow item in listaCortados)
                {
                    string product_id = item["product_id"].ToString()!.Trim();
                    string product_name = item["product_name"].ToString()!.Trim();
                    string unique_code = item["unique_code"].ToString()!.Trim();
                    string width = item["width"].ToString()!.Trim();
                    string length = item["large"].ToString()!.Trim();
                    string splice = item["splice"].ToString()!.Trim();
                    string rollid = item["roll_id"].ToString()!.Trim();
                    string code_per = item["code_person"].ToString()!.Trim();
                    string orden = item["numero"].ToString()!.Trim();
                    string status = item["status"].ToString()!.Trim();
                    string ubic = item["ubic"].ToString()!.Trim();
                    string fecha_crea = item["fecha"].ToString()!.Trim();
                    string despacho = item["despacho"].ToString()!.Trim();
                    string fecha_des = item["fecha_despacho"].ToString()!.Trim();

                    string linea = $"{product_id},{product_name},{unique_code},{width},{length},{splice},{rollid},{code_per},{orden},{status},{ubic},{fecha_crea},{despacho},{fecha_des}";

                    sr.WriteLine(linea);
                }
            }
            //abri el archivo con el programa predeterminado.
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true
            };
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Error al crear el inventario de rollo cortados...: " + ex.Message);
            return false;
        }
    }

    private static bool ExportFileTextFormat(DataRow[] listaMasters)
    {
        try
        {
            string folderPath = System.IO.Path.Combine(Application.StartupPath, "Archivos");
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }
            string filePath = System.IO.Path.Combine(folderPath, "Imaster.txt");
            using (StreamWriter sr = new(filePath))
            {
                foreach (DataRow item in listaMasters)
                {
                    string product_id = item["part_number"].ToString()!.Trim();
                    string product_name = item["product_name"].ToString()!.Trim();
                    string rollid = item["roll_id"].ToString()!.Trim();
                    string width = item["width"].ToString()!.Trim();
                    string lenght = item["lenght"].ToString()!.Trim();
                    string length_Consumido = item["largo_consumido"].ToString()!.Trim();
                    string length_Restante = item["largo_restante"].ToString()!.Trim();
                    string estado = item["estado"].ToString()!.Trim();
                    //string fec_produc = item["fecha_pro"].ToString()!.Trim();
                    //string fec_ingreso = item["fecha_recep"].ToString()!.Trim();
                    //string splice = item["splice"].ToString()!.Trim();
                    //string ubic = item["ubicacion"].ToString()!.Trim();
                    //string tipo_mov = item["tipo_mov"].ToString()!.Trim();

                    string linea = $"{product_id},{product_name},{rollid},{width},{lenght},{length_Consumido}," +
                        $"{length_Restante},{estado}";

                    sr.WriteLine(linea);
                }
            }
            //abri el archivo con el programa predeterminado.
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true
            };
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Error al crear el inventario de masters...: " + ex.Message);
            return false;
        }
    }

    private void GridMaster_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
    {
        if (GridMaster.Columns[e.ColumnIndex].Name == "estado")
        {
            try
            {
                string estado = Convert.ToString(e.Value)!;
                if (estado == "Consumido Total")
                {
                    e.CellStyle.BackColor = System.Drawing.Color.LightCoral;
                    e.CellStyle.ForeColor = System.Drawing.Color.White;
                }
                if (estado == "Desperdicio" || estado == "Agotado")
                {
                    e.CellStyle.BackColor = System.Drawing.Color.Red;
                    e.CellStyle.ForeColor = System.Drawing.Color.White;
                }
                if (estado == "Completo")
                {
                    e.CellStyle.BackColor = System.Drawing.Color.Green;
                    e.CellStyle.ForeColor = System.Drawing.Color.White;
                }
                if (estado == "Parcialmente Consumido")
                {
                    e.CellStyle.BackColor = System.Drawing.Color.Orange;
                    e.CellStyle.ForeColor = System.Drawing.Color.White;
                }
            }
            catch (Exception)
            {
                e.CellStyle.BackColor = System.Drawing.Color.White;
                throw;
            }
        }
    }

    /// <summary>
    /// Pinta la columna "% Disponible" como barra de progreso visual con color
    /// dinámico según el porcentaje (verde/amarillo/naranja/rojo).
    /// </summary>
    private void GridMaster_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0)
        {
            return;
        }

        if (GridMaster.Columns[e.ColumnIndex].Name != "pct_disponible")
        {
            return;
        }

        DataGridViewRow fila = GridMaster.Rows[e.RowIndex];
        if (fila.IsNewRow)
        {
            return;
        }

        double pct = ProgressBarRenderer.CalcularDesdeFila(fila, "length", "length_restante");
        ProgressBarRenderer.PaintCell(e.Graphics, e.CellBounds, e.State, pct, e.CellStyle,
            (e.State & DataGridViewElementStates.Selected) != 0);
        e.Handled = true;
    }

    private async void Bot_buscar_cor_Click(object sender, EventArgs e)
    {
        string? rollid = null, productId = null, productName = null, ubicacion = null;
        string? uniqueCode = null, codePerson = null, numeroOC = null;

        if (rad_rollid_cor.Checked)
            rollid = txt_buscar_cor.Text?.Trim();
        else if (rad_productid_cor.Checked)
            productId = txt_buscar_cor.Text?.Trim();
        else if (rad_productname_cor.Checked)
            productName = txt_buscar_cor.Text?.Trim();
        else if (rad_ubic_cor.Checked)
            ubicacion = txt_buscar_cor.Text?.Trim();
        else if (rad_codeunique_cor.Checked)
            uniqueCode = txt_buscar_cor.Text?.Trim();
        else if (rad_codeperson_cor.Checked)
            codePerson = txt_buscar_cor.Text?.Trim();
        else if (rad_ordencorte_cor.Checked)
            numeroOC = txt_buscar_cor.Text?.Trim();

        try
        {
            Toggleloading(true);
            DataTable? dt = await InventarioService.BuscarRollosCortadosInventario(
                rollid: rollid,
                productId: productId,
                productName: productName,
                ubicacion: ubicacion,
                uniqueCode: uniqueCode,
                codePerson: codePerson,
                numeroOC: numeroOC);

            if (dt != null)
            {
                DvRollos = dt.DefaultView;
                GridRollosCortados.DataSource = DvRollos;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Error al buscar rollos cortados: " + ex.Message, "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Toggleloading(false);
            ContarRegistrosRollos();
        }
    }

    private void Bto_limpiar_cor_Click(object sender, EventArgs e)
    {
        txt_buscar_cor.Text = string.Empty;
        GridRollosCortados.DataSource = "";
        ContarRegistrosRollos();
    }

    private void PictureBox3_Click(object sender, EventArgs e)
    {

    }

    private void ToolStrip1_ItemClicked(object sender, ToolStripItemClickedEventArgs e)
    {

    }

    private void Bot_Reports_Click(object sender, EventArgs e)
    {
        string activeTabtext = TabPages_Inventario.SelectedTab!.Text;

        if (activeTabtext == "Master")
        {
            if (GridMaster.Rows.Count == 0)
            {
                MessageBox.Show("Cargue los datos primero...");
                return;
            }

            try
            {
                ReportService.Reporte_InventarioMaster(this, "Inventario de Master", "Report_Inventario_Master.rdlc");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}");
            }
        }

        if (activeTabtext == "Rollos Cortados")
        {
            if (GridRollosCortados.Rows.Count == 0)
            {
                MessageBox.Show("Cargue los datos primero...");
                return;
            }
            ReportService.Reporte_InventarioRollosCortados(this, "Inventario de Rollos Cortados", "Report_Inventarios_RollosCortados.rdlc");
        }

    }

    private void GridRollosCortados_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
    {
        //obtener el valor de la columna disponible.

        if (GridRollosCortados.Columns[e.ColumnIndex].Name == "colEstado")
        {
            //obtener el valor de la columna disponible.
            bool dispo = Convert.ToBoolean(GridRollosCortados.Rows[e.RowIndex].Cells["disponible"].Value);

            if (dispo)
            {
                //var row = GridRollosCortados.Rows[e.RowIndex];
                //row.DefaultCellStyle.BackColor = System.Drawing.Color.White;
                //row.DefaultCellStyle.ForeColor = System.Drawing.Color.Black;
                e.Value = Properties.Resources.products_dispo;

            }
            else
            {
                //var row = GridRollosCortados.Rows[e.RowIndex];
                //row.DefaultCellStyle.BackColor = System.Drawing.Color.LightCoral;
                //row.DefaultCellStyle.ForeColor = System.Drawing.Color.White;
                e.Value = Properties.Resources.products_nodispo;
            }
        }
    }


    private const string EtiquetaMasterZpl =
            "^FO20,20^A0N,40,40^FD{product_name}^FS\r\n" +
            "^FO20,100^A0N,30,30^FDROLL ID: {rollid}^FS\r\n" +
            "^BY2,3,80\r\n" +
            "^FO20,160^BCN,80,Y,N,N^FD{rollid}^FS\r\n" +
            "^FO20,280^A0N,30,30^FDPRODUCT ID: {product_id}^FS\r\n" +
            "^FO20,330^A0N,30,30^FDWIDTH: {width} in.  LENGTH: {lenght} ft.^FS\r\n" +
            "^FO20,380^A0N,30,30^FDMSI: {msi}  SPLICE: {splice}^FS\r\n" +
            "^FO20,430^A0N,30,30^FDFECHA: {fecha}  ESTADO: {estado}^FS\r\n" +
            "^FO20,480^A0N,30,30^FDUBICACION: {ubicacion}^FS";

    private static string CellValue(DataGridViewRow fila, string columnName)
    {
        if (fila.DataGridView == null || !fila.DataGridView.Columns.Contains(columnName))
        {
            return "";
        }

        object? valor = fila.Cells[columnName].Value;
        return valor?.ToString() ?? "";
    }

    private static string FormatearFecha(string fecha)
    {
        if (DateTime.TryParse(fecha, out DateTime fechaOk))
        {
            return fechaOk.ToString("dd/MM/yyyy");
        }

        return fecha;
    }

    private void Bot_printLabel_Click(object sender, EventArgs e)
    {
        if (ComboPrinters.SelectedItem == null)
        {
            MessageBox.Show("seleccione una impresora primero...");
            return;
        }

        string impresora = ComboPrinters.SelectedItem.ToString()!;
        int impresas = 0;

        foreach (DataGridViewRow fila in GridMaster.Rows)
        {
            bool RowSelect = fila.Cells["colSelPrint"].Value != null && Convert.ToBoolean(fila.Cells["colSelPrint"].Value);

            if (RowSelect)
            {
                Dictionary<string, string> valores = new()
                {
                    { "product_id", CellValue(fila, "product_id") },
                    { "product_name", CellValue(fila, "product_name") },
                    { "rollid", CellValue(fila, "roll_id") },
                    { "fecha", FormatearFecha(CellValue(fila, "fecha_pro")) },
                    { "width", CellValue(fila, "width") },
                    { "lenght", CellValue(fila, "length") },
                    { "msi", CellValue(fila, "msi") },
                    { "splice", CellValue(fila, "splice") },
                    { "estado", CellValue(fila, "estado") },
                    { "ubicacion", CellValue(fila, "ubic") }
                };

                bool ok = ZebraTemplateEngine.Print(impresora, EtiquetaMasterZpl, valores, StandardLabelSizes.Size_4x6_203dpi);
                if (ok)
                {
                    impresas++;
                }
                else
                {
                    MessageBox.Show("Error al imprimir la etiqueta del rollo: " + CellValue(fila, "roll_id"), "Error en impresion", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        if (impresas > 0)
        {
            MessageBox.Show(impresas + " etiqueta(s) impresa(s) correctamente.");
        }
        else
        {
            MessageBox.Show("No se selecciono ninguna fila para imprimir.", "Aviso");
        }
    }

    private void GridRollosCortados_CellContentClick(object sender, DataGridViewCellEventArgs e)
    {

    }

    private void GridMaster_CellContentClick(object sender, DataGridViewCellEventArgs e)
    {

    }

    private void Btn_delete_master_Click(object sender, EventArgs e)
    {
        foreach (DataGridViewRow fila in GridMaster.Rows)
        {
            bool RowSelect = Convert.ToBoolean(fila.Cells["colSelPrint"].Value);
            bool estadoCompleto = fila.Cells["estado"].Value?.ToString()!.ToUpper() == "COMPLETO";

            if (RowSelect)
            {
                if (estadoCompleto)
                {
                    string rollid = fila.Cells["roll_id"].Value?.ToString()!;
                    InventarioService.BorrarMasterDB(rollid);
                }
                else
                {
                    MessageBox.Show("Solo se pueden eliminar los master que esten en estado COMPLETO...");
                }

            }
        }

        MessageBox.Show("Proceso terminado...");
    }

    private void Label13_Click(object sender, EventArgs e)
    {

    }

    private void Rad_MasterCompleto_CheckedChanged(object sender, EventArgs e)
    {
        rad_rollid.Checked = false;
    }

    private void Rad_MasterParcial_CheckedChanged(object sender, EventArgs e)
    {
        rad_rollid.Checked = false;
    }

    private void Rad_MasterConsumido_CheckedChanged(object sender, EventArgs e)
    {
        rad_rollid.Checked = false;
    }

    private void GroupBox1_Enter(object sender, EventArgs e)
    {

    }

    private void Btn_dropmaster_Click(object sender, EventArgs e)
    {
        //Mostrar mensaje de confirmacion antes de eliminar todos los master.
        DialogResult resultado = MessageBox.Show("� Esta seguro de eliminar todos los datos de la tabla de masters.?",
            "Advertencia", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

        if (resultado == DialogResult.Yes)
        {
            InventarioService.DropTableInit(cbo_tabla.SelectedIndex);
            MessageBox.Show("Se eliminaron los datos correctamente.", "Aviso");
        }
        else
        {
            MessageBox.Show("Acci�n cancelada", "Aviso");
        }
    }

    private void Btn_load_data_Click(object sender, EventArgs e)
    {
        Toggleloading(true);
        Grid_Items.DataSource = "";
        // Cada carga empieza de cero: si no se limpian las dos listas, al
        // cambiar de hoja se guardarian (o se crearian) datos de la anterior.
        lista.Clear();
        listaRollos.Clear();
        // La lista de productos que no existian tambien es de la hoja anterior.
        ListaProductsNotFound.Clear();
        try
        {
            if (rad_master.Checked)
            {
                LoadDataMaster();
            }
            if (rad_rollos.Checked)
            {
                LoadDataRolloCortados();
            }
        }
        finally
        {
            Toggleloading(false);
        }

        chk_saveproductsnotfound.Enabled = true;
    }

    private void LoadDataRolloCortados()
    {
        listaRollos.Clear();
        string filePath = txt_file_path.Text.Trim();
        if (string.IsNullOrWhiteSpace(filePath))
        {
            MessageBox.Show("seleccione la hoja de excel primero...");
            return;
        }
        try
        {
            using XLWorkbook workbook = new XLWorkbook(filePath);
            IXLWorksheet worksheet = workbook.Worksheet(1);
            //Empiezo en la fila 2 por los encabezados.
            IEnumerable<IXLRow> filas = worksheet.Rows().Skip(1);
            // recorro filas donde esta la data de la hoja.
            //crear el validador de excel.
            ExcelValidator validator = new ExcelValidator();
            int itemno = 1;
            foreach (IXLRow? item in filas)
            {
                RolloCortado producto = new()
                {
                    item = itemno++,
                    Product_Id = item.Cell(1).Value.ToString(),
                    Product_Name = item.Cell(2).Value.ToString(),
                    Width = validator.TryGetDouble(item.Cell(3), worksheet),
                    Length = validator.TryGetDouble(item.Cell(4), worksheet),
                    Msi = validator.TryGetDouble(item.Cell(5), worksheet),
                    UniqueCode = item.Cell(6).Value.ToString(),
                    Splice = (int)(double)item.Cell(7).Value,
                    Code_Person = item.Cell(8).Value.ToString(),
                    Ubicacion = item.Cell(9).Value.ToString()
                };
                listaRollos.Add(producto);
                txt_log_notifications.Text = validator.Errores.ToString();
            }
            Grid_Items.DataSource = listaRollos;
            AplicarEstilosGrid(Grid_Items);






        }
        catch (System.IO.IOException ex)
        {
            MessageBox.Show("Error al tratar de abrir la hoja de excel, " +
                "si esta abierta por favor cierrela y vuelva a intentarlo...[error code:] " + ex.Message);
        }
        txt_number_rows.Text = Grid_Items.Rows.Count.ToString();



    }


    private void LoadDataMaster()
    {
        lista.Clear();
        string filePath = txt_file_path.Text.Trim();

        if (string.IsNullOrWhiteSpace(filePath))
        {
            MessageBox.Show("seleccione la hoja de excel primero...");
            return;
        }
        //leer la hoja de excel.
        ExcelValidator validator = new ExcelValidator();
        try
        {
            LecturaMasterResultado lectura = MasterExcelReader.Leer(filePath);
            foreach (string error in lectura.Errores.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries))
            {
                validator.NotificarProductoNoexiste(error);
            }
            foreach (ProductMAP producto in lectura.Filas)
            {
                lista.Add(producto);
            }
            Grid_Items.DataSource = lista;
            AplicarEstilosGrid(Grid_Items);
            txt_log_notifications.Text = validator.Errores.ToString();
            txt_errors.Text = ContarErrores(validator).ToString();
            //2.- validar productos que no existen en la base de datos
            if (chk_valid_products.Checked && rad_master.Checked)
            {
                //validacion solo para master
                ValidProductsMasterNotFoundDB();
            }
            //3.- Validar que rollid no se repitan. 
            if (chk_repeat_rollid.Checked && rad_master.Checked)
            {
                ValidFieldsMasterExcelSheet(validator);

            }
        }
        catch (System.IO.IOException ex)
        {
            MessageBox.Show("Error al tratar de abrir la hoja de excel, " +
                "si esta abierta por favor cierrela y vuelva a intentarlo...[error code:] " + ex.Message);
        }
        catch (System.InvalidOperationException ex)
        {
            MessageBox.Show("No se pudo leer el archivo, verifique que sea un archivo de excel valido. [error code:] " + ex.Message);
        }
        txt_number_rows.Text = Grid_Items.Rows.Count.ToString();
    }

    /// <summary>Cuenta las lineas de error del validador (sin contar la linea vacia final).</summary>
    private static int ContarErrores(ExcelValidator validator)
    {
        return validator.Errores.ToString().Split(Environment.NewLine).Length - 1;
    }

    private void Btn_plantilla_Click(object sender, EventArgs e)
    {
        SaveFileDialog dialog = new()
        {
            Filter = "Excel Files|*.xlsx",
            FileName = "Plantilla_Inventario_Master.xlsx",
            Title = "Descargar plantilla de inventario"
        };
        if (dialog.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        Result resultado = InventarioService.CrearPlantillaMaster(dialog.FileName);
        if (resultado.IsSuccess)
        {
            MessageBox.Show("Plantilla descargada correctamente, llene las columnas y cargue la hoja con el boton Buscar Hoja...");
        }
        else
        {
            MessageBox.Show(resultado.Error);
        }
    }




    private void ValidFieldsMasterExcelSheet(ExcelValidator ev)
    {
        string filasduplex = "";

        List<IGrouping<string, ProductMAP>> rollid_duplex = lista.GroupBy(r => r.Rollid)
            .Where(g => g.Count() > 1).ToList();

        if (rollid_duplex.Count != 0)
        {
            foreach (IGrouping<string, ProductMAP> grupo in rollid_duplex)
            {

                filasduplex = string.Join(",", grupo.Select(r => r.ItemNo.ToString()));


                txt_log_notifications.Text += $"El rollid {grupo.Key} " +
                    $"se repite {grupo.Count()} veces en las filas {filasduplex}.\n";
            }
        }
        //NUMERO DE ERRORES    
        int numeroDeLineas = (ev.Errores.ToString().Split(Environment.NewLine).Length) - 1;
        txt_errors.Text = numeroDeLineas.ToString();
        // Se anota, no se sustituye: antes esta linea borraba del log los
        // avisos "PRODUCTO NO EXISTE" que se escriben justo antes, y el usuario
        // perdia la lista de los productos que faltaban.
        txt_log_notifications.Text += ev.Errores.ToString();
    }

    private void ValidProductsMasterNotFoundDB()
    {
        // Se calcula desde la hoja, no desde una lista acumulada: la hoja tiene
        // una fila por rollo y el mismo product_id se repite muchas veces.
        List<Product> faltantes = ObtenerProductosFaltantes(esMaster: true);

        ListaProductsNotFound.Clear();
        ListaProductsNotFound.AddRange(faltantes);

        foreach (Product producto in faltantes)
        {
            txt_log_notifications.Text += "-> PRODUCTO NO EXISTE: " +
                $"[ {producto.Product_id} - {producto.Product_Name} ]{Environment.NewLine}";
        }
    }

    /// <summary>
    /// Devuelve los productos de la hoja cargada que no existen en la base de
    /// datos, sin repetir el mismo product_id. Sirve tanto para la hoja de
    /// masters como para la de rollos cortados.
    /// </summary>
    /// <param name="esMaster">True para leer la lista de masters; false para rollos cortados.</param>
    /// <returns>Productos faltantes, ya deduplicados por product_id.</returns>
    private List<Product> ObtenerProductosFaltantes(bool esMaster)
    {
        IEnumerable<(string Id, string Nombre)> filas = esMaster
            ? lista.Select(item => (item.Product_Id, item.Product_Name))
            : listaRollos.Select(item => (item.Product_Id, item.Product_Name));

        List<(string Id, string Nombre)> productosUnicos = filas
            .Where(item => !string.IsNullOrWhiteSpace(item.Id))
            .GroupBy(item => item.Id.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(grupo => (Id: grupo.Key, Nombre: grupo.First().Nombre))
            .ToList();

        if (productosUnicos.Count == 0)
        {
            return [];
        }

        // Una sola consulta para todos los codigos: comprobar uno por uno era
        // una llamada a SQL Server por cada producto de la hoja.
        HashSet<string> existentes = new(
            InventarioService.GetExistingProductIds(productosUnicos.Select(item => item.Id)),
            StringComparer.OrdinalIgnoreCase);

        return productosUnicos
            .Where(item => !existentes.Contains(item.Id))
            .Select(item => new Product
            {
                Product_id = item.Id,
                Product_Name = item.Nombre,
            })
            .ToList();
    }
    private void DefineColumnsGridMaster()
    {
        if (Grid_Items.Columns.Count > 1)
        {
            Grid_Items.Columns.Clear();
        }
        Grid_Items.AutoGenerateColumns = false;
        CommonService.ADD_COLUMN_GRID("item", 30, "It.", "itemNo", Grid_Items);
        CommonService.ADD_COLUMN_GRID("product_id", 50, "Product Id.", "product_id", Grid_Items);
        CommonService.ADD_COLUMN_GRID("product_name", 300, "Product Name", "product_name", Grid_Items);
        CommonService.ADD_COLUMN_GRID("rollid", 70, "Roll-Id", "rollid", Grid_Items);
        CommonService.ADD_COLUMN_GRID("width", 70, "Width [Inch.]", "Width", Grid_Items);
        CommonService.ADD_COLUMN_GRID("lenght", 70, "Length [Pies.]", "length", Grid_Items);
        CommonService.ADD_COLUMN_GRID("splice", 70, "Splice", "splice", Grid_Items);
        CommonService.ADD_COLUMN_GRID("fecha_fabricacion", 70, "Fecha Produccion", "fecha_produccion", Grid_Items);
        CommonService.ADD_COLUMN_GRID("recep", 70, "Recepcion", "factura", Grid_Items);
        CommonService.ADD_COLUMN_GRID("ubic", 70, "Ubicacion", "ubic", Grid_Items);
        CommonService.ADD_COLUMN_GRID("fecha_llegada", 70, "Fecha Llegada", "fecha_llegada", Grid_Items);
        CommonService.ADD_COLUMN_GRID("paleta", 70, "Paleta", "paleta", Grid_Items);
    }
    private void Rad_master_CheckedChanged(object sender, EventArgs e)
    {
        if (rad_master.Checked)
        {
            int option = 1;
            Grid_Items.DataSource = "";
            DefineColumnGridType(option);
        }

    }

    private void DefineColumnGridType(int option)
    {
        if (option == 1)
        {
            DefineColumnsGridMaster();
        }
        if (option == 4)
        {
            DefineColumnsGridRollosCortados();
        }
    }

    private void DefineColumnsGridRollosCortados()
    {
        if (Grid_Items.Columns.Count > 1)
        {
            Grid_Items.Columns.Clear();
        }
        Grid_Items.AutoGenerateColumns = false;
        CommonService.ADD_COLUMN_GRID("item", 30, "It.", "item", Grid_Items);
        CommonService.ADD_COLUMN_GRID("product_id", 50, "Product Id.", "product_id", Grid_Items);
        CommonService.ADD_COLUMN_GRID("product_name", 300, "Product Name", "product_name", Grid_Items);
        CommonService.ADD_COLUMN_GRID("width", 70, "Width [Inch.]", "Width", Grid_Items);
        CommonService.ADD_COLUMN_GRID("lenght", 70, "Length [Pies.]", "length", Grid_Items);
        CommonService.ADD_COLUMN_GRID("msi", 70, "Msi.", "msi", Grid_Items);
        CommonService.ADD_COLUMN_GRID("uniquecode", 100, "Codigo Unico", "uniquecode", Grid_Items);
        CommonService.ADD_COLUMN_GRID("splice", 70, "Splice", "splice", Grid_Items);
        CommonService.ADD_COLUMN_GRID("code_person", 70, "Codigo Personalizado", "code_person", Grid_Items);
        CommonService.ADD_COLUMN_GRID("ubic", 70, "Ubicacion", "ubicacion", Grid_Items);

    }

    private async void Btn_saveDatabase_Click(object sender, EventArgs e)
    {
        // Las validaciones van antes del loading: si falta algo no tiene
        // sentido encender el cartel de "cargando" para apagarlo enseguida.
        if (!int.TryParse(txt_errors.Text, out int errors))
        {
            MessageBox.Show("No se pudo leer el contador de errores de la hoja...");
            return;
        }

        if (errors > 0)
        {
            MessageBox.Show("No se pueden Guardar los datos mientra la hoja de excel tenga errores en los datos...");
            return;
        }

        // validar ssi se cargo la hoja de excel.
        if (txt_file_name.Text.Length == 0)
        {
            MessageBox.Show("seleccione la hoja de excel primero...");
            return;
        }

        //validar tipo de producto
        if (!rad_master.Checked && !rad_rollos.Checked)
        {
            MessageBox.Show("debe seleccionar el tipo de producto...");
            return;
        }

        //validar que esten cargados los datos.
        if (Grid_Items.Rows.Count == 0)
        {
            MessageBox.Show("cargue los datos, desde la hoja");
            return;
        }

        bool crearProductos = chk_saveproductsnotfound.Checked;
        bool esMaster = rad_master.Checked;

        (int ProductosCreados, int ProductosYaExistian, int ProductosFallidos,
            int Guardados, int Omitidos, int Fallidos, List<string> Log) resultado;
        try
        {
            ToggleloadingCarga(true);

            // Un solo trabajo en segundo plano: si el check esta marcado, se
            // crean primero los productos de la hoja que no existen y despues
            // se guarda el inventario. Asi el usuario no tiene que pulsar
            // "Ejecutar" y luego "Guardar BD".
            resultado = await Task.Run(() => GuardarInventario(crearProductos, esMaster));
        }
        catch (Exception ex)
        {
            MessageBox.Show("Error al guardar los datos del inventario, error code => " + ex);
            return;
        }
        finally
        {
            ToggleloadingCarga(false);
        }

        // El log se escribe aqui, en el hilo de UI: el guardado corre en segundo
        // plano y tocar un control desde ahi es una operacion cruzada entre hilos.
        VolcarLog(resultado.Log);
        MostrarResultadoGuardado(
            MensajeGuardadoCompleto(resultado, crearProductos, esMaster),
            resultado.Fallidos > 0 || resultado.ProductosFallidos > 0);

        if (crearProductos)
        {
            // Ya no hay pendientes que crear para esta hoja. El catalogo de
            // Productos se refresca para que muestre los productos nuevos.
            ListaProductsNotFound.Clear();
            await RefrescarCatalogoDeProductosAsync();
        }
    }

    /// <summary>
    /// Guarda los masters de la hoja en la base de datos. No escribe en la
    /// interfaz: devuelve el resumen y las lineas del log, que se escriben
    /// despues, en el hilo de UI.
    /// </summary>
    /// <returns>
    /// Cuantos registros se guardaron, cuantos se omitieron porque ya existian,
    /// cuantos fallaron y las lineas para el log.
    /// </returns>
    private (int Guardados, int Omitidos, int Fallidos, List<string> Log) GuardarMasterBD()
    {
        int guardados = 0;
        int omitidos = 0;
        int fallidos = 0;
        List<string> log = [];

        //validar la lista para que no se repita en la base de datos
        foreach (ProductMAP item in lista)
        {
            if (InventarioService.ValidRollId(item.Rollid))
            {
                omitidos++;
                log.Add("RollId ya existe en la base datos => " + item.Rollid);
                continue;
            }

            //Guardar en Base de Datos.
            if (InventarioService.SaveMasterInitialDB(item))
            {
                guardados++;
            }
            else
            {
                fallidos++;
                log.Add("No se pudo guardar el master => " + item.Rollid);
            }
        }

        return (guardados, omitidos, fallidos, log);
    }

    /// <summary>
    /// Guarda los rollos cortados de la hoja en la base de datos. Como
    /// GuardarMasterBD, devuelve el resumen y no escribe en la interfaz.
    /// </summary>
    private (int Guardados, int Omitidos, int Fallidos, List<string> Log) GuardarRolloCortados()
    {
        int guardados = 0;
        int fallidos = 0;
        List<string> log = [];

        foreach (RolloCortado item in listaRollos)
        {
            if (InventarioService.SaveRolloCortado(item))
            {
                guardados++;
            }
            else
            {
                fallidos++;
                log.Add("No se pudo guardar el rollo cortado => " + item.Roll_Id);
            }
        }

        return (guardados, 0, fallidos, log);
    }

    /// <summary>
    /// Guardado completo de la pestana: si se pidio, crea primero los productos
    /// de la hoja que no existen y despues guarda el inventario. No escribe en
    /// la interfaz; devuelve el resumen y el log para que los muestre el hilo
    /// de UI.
    /// </summary>
    /// <param name="crearProductos">True si el check de crear productos esta marcado.</param>
    /// <param name="esMaster">True para guardar masters; false para rollos cortados.</param>
    /// <returns>
    /// Cuantos productos se crearon, ya existian o fallaron, cuantos registros
    /// de inventario se guardaron, omitieron o fallaron, y las lineas del log.
    /// </returns>
    private (int ProductosCreados, int ProductosYaExistian, int ProductosFallidos,
        int Guardados, int Omitidos, int Fallidos, List<string> Log) GuardarInventario(
        bool crearProductos, bool esMaster)
    {
        List<string> log = [];
        int productosCreados = 0;
        int productosYaExistian = 0;
        int productosFallidos = 0;

        if (crearProductos)
        {
            try
            {
                List<Product> faltantes = ObtenerProductosFaltantes(esMaster);
                var resultadoProductos = SaveProductsNotDFoundDB(faltantes, esMaster);

                productosCreados = resultadoProductos.Creados;
                productosYaExistian = resultadoProductos.YaExistian;
                productosFallidos = resultadoProductos.Fallidos;
                log.AddRange(resultadoProductos.Log);
            }
            catch (Exception ex)
            {
                // Un problema creando productos no puede impedir que se guarden
                // los masters/rollos: se anota y se sigue con el inventario.
                productosFallidos = 1;
                log.Add("No se pudieron crear los productos que no existian => " + ex.Message);
            }
        }

        var resultadoInventario = esMaster ? GuardarMasterBD() : GuardarRolloCortados();
        log.AddRange(resultadoInventario.Log);

        return (productosCreados, productosYaExistian, productosFallidos,
            resultadoInventario.Guardados, resultadoInventario.Omitidos,
            resultadoInventario.Fallidos, log);
    }

    /// <summary>
    /// Escribe las lineas del log en el panel de notificaciones. Se llama en el
    /// hilo de UI, nunca desde el guardado en segundo plano.
    /// </summary>
    private void VolcarLog(IEnumerable<string> lineas)
    {
        string texto = string.Join(Environment.NewLine, lineas);
        if (texto.Length > 0)
        {
            txt_log_notifications.Text += texto + Environment.NewLine;
        }
    }

    /// <summary>
    /// Mensaje de resultado del guardado. El conteo va en el mensaje porque
    /// "se guardo correctamente" sin numeros no dice nada: puede que se
    /// guardaran 5 de 120.
    /// </summary>
    private string MensajeGuardado((int Guardados, int Omitidos, int Fallidos, List<string> Log) resultado)
        => MensajeGuardado(resultado, rad_master.Checked);

    /// <summary>
    /// Compone el mensaje del inventario para el tipo de hoja indicado. Es
    /// estatico para poder probarlo sin depender del radio seleccionado.
    /// </summary>
    private static string MensajeGuardado(
        (int Guardados, int Omitidos, int Fallidos, List<string> Log) resultado,
        bool esMaster)
    {
        string tipo = esMaster ? "masters" : "rollos cortados";
        string mensaje = $"Se guardaron {resultado.Guardados} {tipo} correctamente.";

        if (resultado.Omitidos > 0)
        {
            mensaje += Environment.NewLine + $"{resultado.Omitidos} omitidos por ya existir en la base de datos.";
        }

        if (resultado.Fallidos > 0)
        {
            mensaje += Environment.NewLine + $"{resultado.Fallidos} no se pudieron guardar (revisar el log de la pestana).";
        }

        return mensaje;
    }

    /// <summary>
    /// Mensaje unico del guardado integrado: productos creados (si el check
    /// estaba marcado) y registros de inventario guardados.
    /// </summary>
    private static string MensajeGuardadoCompleto(
        (int ProductosCreados, int ProductosYaExistian, int ProductosFallidos,
            int Guardados, int Omitidos, int Fallidos, List<string> Log) resultado,
        bool crearProductos,
        bool esMaster)
    {
        string mensaje = string.Empty;
        int productosIntentados = resultado.ProductosCreados
            + resultado.ProductosYaExistian
            + resultado.ProductosFallidos;

        if (crearProductos && productosIntentados > 0)
        {
            mensaje = MensajeProductosCreados(
                resultado.ProductosCreados,
                resultado.ProductosYaExistian,
                resultado.ProductosFallidos)
                + Environment.NewLine + Environment.NewLine;
        }

        return mensaje + MensajeGuardado(
            (resultado.Guardados, resultado.Omitidos, resultado.Fallidos, resultado.Log),
            esMaster);
    }

    /// <summary>
    /// Aviso del resultado de un guardado. Vive en un metodo aparte, y no en un
    /// MessageBox en linea, para que las pruebas puedan sustituir el dialogo
    /// modal por una llamada recorded: un MessageBox de verdad dentro de un
    /// test lo dejaria colgado.
    /// </summary>
    protected virtual void MostrarResultadoGuardado(string mensaje, bool hayFallos)
        => MessageBox.Show(mensaje, "Inventario", MessageBoxButtons.OK,
            hayFallos ? MessageBoxIcon.Warning : MessageBoxIcon.Information);




    private async void Btn_accion_Click(object sender, EventArgs e)
    {
        //Guardar los productos no encontrados en la base de datos.
        if (!chk_saveproductsnotfound.Checked)
        {
            return;
        }

        if (ListaProductsNotFound.Count == 0)
        {
            MostrarResultadoGuardado("No hay productos pendientes de crear en la base de datos.", false);
            return;
        }

        (int Creados, int YaExistian, int Fallidos, List<string> Log) resultado;
        try
        {
            ToggleloadingCarga(true);
            //btn_accion.Enabled = false;

            // Va en segundo plano: cada alta es una llamada a SQL Server y, hecha
            // en el hilo de UI, congelaba la ventana sin dejar ver el cartel.
            resultado = await Task.Run(SaveProductsNotDFoundDB);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Error al crear los productos que no existian, error code => " + ex);
            return;
        }
        finally
        {
            ToggleloadingCarga(false);
            //btn_accion.Enabled = true;
        }

        // El log se escribe aqui, en el hilo de UI: la creacion corre en segundo
        // plano y tocar un control desde ahi es una operacion cruzada entre hilos.
        VolcarLog(resultado.Log);
        MostrarResultadoGuardado(
            MensajeProductosCreados(resultado.Creados, resultado.YaExistian, resultado.Fallidos),
            resultado.Fallidos > 0);

        // La lista se vacia: si se vuelve a pulsar "Ejecutar" no se reintenta crear
        // lo ya creado (y no reventan las claves primarias duplicadas).
        ListaProductsNotFound.Clear();

        // El catalogo de Productos se recarga SIEMPRE. No solo cuando se crea algo:
        // el catalogo es una instantanea en memoria (se cargo al abrir el modulo) y
        // el usuario puede tener un producto que ya existia y aun asi no lo veria
        // hasta cerrar y reabrir la pestana.
        await RefrescarCatalogoDeProductosAsync();
    }

    /// <summary>
    /// Recarga el catalogo de Productos si la pestana esta abierta. El catalogo es
    /// una instantanea en memoria (se carga al abrir el modulo), asi que sin esto el
    /// producto recien creado no se veria hasta cerrar y reabrir la pestana.
    /// </summary>
    private async Task RefrescarCatalogoDeProductosAsync()
    {
        FrmProductos? productos = _formManager?.Obtener<FrmProductos>();
        if (productos is not null)
        {
            await productos.RefrescarCatalogoAsync();
        }
    }

    /// <summary>
    /// Crea en la base de datos los productos de la hoja que no existian. No
    /// escribe en la interfaz: devuelve el resumen y las lineas del log, que se
    /// escriben despues, en el hilo de UI.
    /// </summary>
    /// <remarks>
    /// El servicio devuelve false cuando la base de datos rechaza la fila y NO
    /// relanza la excepcion, asi que el exito se mira en el bool devuelto: antes
    /// el resultado se ignoraba y se decia "se creo el producto" aunque el INSERT
    /// hubiera fallado.
    /// </remarks>
    private (int Creados, int YaExistian, int Fallidos, List<string> Log) SaveProductsNotDFoundDB()
        => SaveProductsNotDFoundDB(ListaProductsNotFound, esMaster: true);

    /// <summary>
    /// Crea los productos indicados, en la categoria que corresponde a la hoja.
    /// La categoria es exclusiva: master o rollo cortado, nunca las dos.
    /// </summary>
    /// <param name="productos">Productos que se quieren crear.</param>
    /// <param name="esMaster">True para crearlos como Master; false como RolloCortado.</param>
    private (int Creados, int YaExistian, int Fallidos, List<string> Log) SaveProductsNotDFoundDB(
        IEnumerable<Product> productos, bool esMaster)
    {
        int creados = 0;
        int yaExistian = 0;
        int fallidos = 0;
        List<string> log = [];

        //recorrer la lista de productos no encotrados.
        foreach (Product item in productos)
        {
            Product producto = new Product
            {
                Product_id = item.Product_id,
                Product_Name = item.Product_Name,
                Product_Description = item.Product_Name,
                Master = esMaster,
                Anulado = false,
                Hoja = false,
                Graphics = false,
                RolloCortado = !esMaster,
            };

            // Se vuelve a comprobar ANTES de insertar. Entre la carga de la hoja y
            // este momento el producto puede haberse creado (o la comprobacion
            // inicial pudo fallar por un error de conexion, que el servicio
            // reporta como "no existe"). Insertar a ciegas es lo que reventaba con
            // "Infraccion de la restriccion PRIMARY KEY".
            if (InventarioService.ValidProductid(producto.Product_id))
            {
                yaExistian++;
                log.Add($"El producto {producto.Product_id} ya existia en la base de datos.");
                continue;
            }

            if (InventarioService.InsertProduct(producto))
            {
                creados++;
                log.Add($"Se creo el producto {producto.Product_id} " +
                    $"- {producto.Product_Name} en la base de datos.");
            }
            else if (InventarioService.ValidProductid(producto.Product_id))
            {
                // Lo creo otra sesion entre medias: no es un fallo.
                yaExistian++;
                log.Add($"El producto {producto.Product_id} ya existia en la base de datos.");
            }
            else
            {
                fallidos++;
                log.Add($"No se pudo crear el producto {producto.Product_id} " +
                    $"- {producto.Product_Name}.");
            }
        }

        return (creados, yaExistian, fallidos, log);
    }

    /// <summary>
    /// Resumen de la creacion de los productos que no existian en la base de datos.
    /// </summary>
    /// <param name="creados">Productos nuevos creados.</param>
    /// <param name="yaExistian">Productos que ya estaban y no se han vuelto a crear.</param>
    /// <param name="fallidos">Productos que no se han podido crear.</param>
    private static string MensajeProductosCreados(int creados, int yaExistian, int fallidos)
    {
        string mensaje = creados switch
        {
            0 => "No se creo ningun producto nuevo.",
            1 => "Se creo 1 producto en la base de datos.",
            _ => $"Se crearon {creados} productos en la base de datos.",
        };

        if (yaExistian > 0)
        {
            mensaje += Environment.NewLine + $"{yaExistian} ya existian en la base de datos.";
        }

        if (fallidos > 0)
        {
            mensaje += Environment.NewLine +
                $"{fallidos} no se pudieron crear (revisar el log de la pestana).";
        }

        return mensaje;
    }

    private void Btn_clearGrid_Click(object sender, EventArgs e)
    {
        Grid_Items.DataSource = "";
        lista.Clear();
        listaRollos.Clear();
        // Sin esto la lista de productos que no existian se acumulaba entre
        // cargas: al guardar otra vez se intentaba crear de nuevo lo ya creado
        // y el alta fallaba por clave primaria duplicada.
        ListaProductsNotFound.Clear();
    }

    private void Rad_rollos_CheckedChanged_1(object sender, EventArgs e)
    {
        if (rad_rollos.Checked)
        {
            int option = 4;
            Grid_Items.DataSource = "";
            DefineColumnGridType(option);
        }
    }

    private void TabPages_Inventario_SelectedIndexChanged(object sender, EventArgs e)
    {

    }

    private void radioButton1_CheckedChanged(object sender, EventArgs e)
    {

    }
}
public class ColumnaType
{
    public string Description { get; set; } = null!;
    public int Index { get; set; }
    public string TipoValor { get; set; } = null!;

    public string InfoParaDisplay
    {
        get
        {
            // PadRight alinea el texto agregando espacios a la derecha.
            // Ajusta el n�mero (25) seg�n el ancho que necesites para la primera columna.
            return $"{Description}{TipoValor}{Index}";
        }
    }
}


