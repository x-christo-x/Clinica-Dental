using Microsoft.EntityFrameworkCore;
using ClinicaDental.Models.Entities;

namespace ClinicaDental.Models
{
    public class ClinicaDbContext : DbContext
    {
        public ClinicaDbContext(DbContextOptions<ClinicaDbContext> options)
            : base(options)
        {
        }

        public DbSet<rol> roles { get; set; }
        public DbSet<usuario> usuarios { get; set; }
        public DbSet<especialidad> especialidades { get; set; }
        public DbSet<empleado> empleados { get; set; }
        public DbSet<odontologo> odontologos { get; set; }
        public DbSet<servicio> servicios { get; set; }
        public DbSet<odontologo_servicio> odontologo_servicios { get; set; }
        public DbSet<horario> horarios { get; set; }
        public DbSet<bloqueo_agenda> bloqueos_agenda { get; set; }
        public DbSet<paciente> pacientes { get; set; }
        public DbSet<responsable> responsables { get; set; }
        public DbSet<paciente_responsable> paciente_responsables { get; set; }
        public DbSet<cita> citas { get; set; }
        public DbSet<recordatorio_cita> recordatorios_cita { get; set; }
        public DbSet<historia_clinica> historias_clinicas { get; set; }
        public DbSet<consulta> consultas { get; set; }
        public DbSet<diagnostico> diagnosticos { get; set; }
        public DbSet<odontograma_registro> odontogramas_registro { get; set; }
        public DbSet<tratamiento> tratamientos { get; set; }
        public DbSet<detalle_tratamiento> detalle_tratamientos { get; set; }
        public DbSet<pago> pagos { get; set; }
        public DbSet<auditoria> auditorias { get; set; }
        public DbSet<archivo_paciente> archivos_paciente { get; set; }
        public DbSet<portal_contenido> portal_contenidos { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            #region Configuración de Tablas y Llaves Primarias

            modelBuilder.Entity<rol>().ToTable("rol").HasKey(e => e.id_rol);
            modelBuilder.Entity<usuario>().ToTable("usuario").HasKey(e => e.id_usuario);
            modelBuilder.Entity<especialidad>().ToTable("especialidad").HasKey(e => e.id_especialidad);
            modelBuilder.Entity<empleado>().ToTable("empleado").HasKey(e => e.id_empleado);
            modelBuilder.Entity<odontologo>().ToTable("odontologo").HasKey(e => e.id_odontologo);
            modelBuilder.Entity<servicio>().ToTable("servicio").HasKey(e => e.id_servicio);
            modelBuilder.Entity<odontologo_servicio>().ToTable("odontologo_servicio").HasKey(e => e.id_odontologo_servicio);
            modelBuilder.Entity<horario>().ToTable("horario").HasKey(e => e.id_horario);
            modelBuilder.Entity<bloqueo_agenda>().ToTable("bloqueo_agenda").HasKey(e => e.id_bloqueo);
            modelBuilder.Entity<paciente>().ToTable("paciente").HasKey(e => e.id_paciente);
            modelBuilder.Entity<responsable>().ToTable("responsable").HasKey(e => e.id_responsable);
            modelBuilder.Entity<paciente_responsable>().ToTable("paciente_responsable").HasKey(e => e.id_paciente_responsable);
            modelBuilder.Entity<cita>().ToTable("cita").HasKey(e => e.id_cita);
            modelBuilder.Entity<recordatorio_cita>().ToTable("recordatorio_cita").HasKey(e => e.id_recordatorio);
            modelBuilder.Entity<historia_clinica>().ToTable("historia_clinica").HasKey(e => e.id_historia_clinica);
            modelBuilder.Entity<consulta>().ToTable("consulta").HasKey(e => e.id_consulta);
            modelBuilder.Entity<diagnostico>().ToTable("diagnostico").HasKey(e => e.id_diagnostico);
            modelBuilder.Entity<odontograma_registro>().ToTable("odontograma_registro").HasKey(e => e.id_registro);
            modelBuilder.Entity<tratamiento>().ToTable("tratamiento").HasKey(e => e.id_tratamiento);
            modelBuilder.Entity<detalle_tratamiento>().ToTable("detalle_tratamiento").HasKey(e => e.id_detalle_tratamiento);
            modelBuilder.Entity<pago>().ToTable("pago").HasKey(e => e.id_pago);
            modelBuilder.Entity<auditoria>().ToTable("auditoria").HasKey(e => e.id_auditoria);
            modelBuilder.Entity<archivo_paciente>().ToTable("archivo_paciente").HasKey(e => e.id_archivo);
            modelBuilder.Entity<portal_contenido>().ToTable("portal_contenido", table =>
                table.HasCheckConstraint("ck_portal_contenido_referencia",
                    "(tipo = 'ESPECIALISTA' AND id_odontologo IS NOT NULL AND id_servicio IS NULL) OR (tipo = 'SERVICIO' AND id_servicio IS NOT NULL AND id_odontologo IS NULL)"))
                .HasKey(e => e.id_portal_contenido);
            modelBuilder.Entity<portal_contenido>().HasIndex(e => e.id_odontologo).IsUnique();
            modelBuilder.Entity<portal_contenido>().HasIndex(e => e.id_servicio).IsUnique();
            modelBuilder.Entity<portal_contenido>().HasOne(e => e.odontologo_navigation).WithMany().HasForeignKey(e => e.id_odontologo).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<portal_contenido>().HasOne(e => e.servicio_navigation).WithMany().HasForeignKey(e => e.id_servicio).OnDelete(DeleteBehavior.Cascade);

            #endregion

            #region Configuración de Propiedades y Restricciones

            // usuario
            modelBuilder.Entity<usuario>()
                .Property(u => u.username).HasMaxLength(60);
            modelBuilder.Entity<usuario>()
                .Property(u => u.email).HasMaxLength(120);
            modelBuilder.Entity<usuario>()
                .Property(u => u.activo).HasDefaultValue(true);
            modelBuilder.Entity<usuario>()
                .Property(u => u.creado_en).HasDefaultValueSql("CURRENT_TIMESTAMP");

            // especialidad
            modelBuilder.Entity<especialidad>()
                .Property(e => e.nombre).HasMaxLength(80);

            // empleado
            modelBuilder.Entity<empleado>()
                .Property(e => e.documento).HasMaxLength(30);
            modelBuilder.Entity<empleado>()
                .Property(e => e.nombres).HasMaxLength(100);
            modelBuilder.Entity<empleado>()
                .Property(e => e.apellidos).HasMaxLength(100);
            modelBuilder.Entity<empleado>()
                .Property(e => e.cargo).HasMaxLength(60);

            // odontologo
            modelBuilder.Entity<odontologo>()
                .Property(o => o.matricula).HasMaxLength(40);
            modelBuilder.Entity<odontologo>()
                .Property(o => o.nombres).HasMaxLength(100);
            modelBuilder.Entity<odontologo>()
                .Property(o => o.apellidos).HasMaxLength(100);

            // servicio
            modelBuilder.Entity<servicio>()
                .Property(s => s.codigo).HasMaxLength(20);
            modelBuilder.Entity<servicio>()
                .Property(s => s.nombre).HasMaxLength(120);
            modelBuilder.Entity<servicio>()
                .Property(s => s.area).HasMaxLength(40);

            // odontologo_servicio
            modelBuilder.Entity<odontologo_servicio>()
                .Property(os => os.precio_personalizado).HasColumnType("numeric(10,2)");

            // horario
            modelBuilder.Entity<horario>()
                .Property(h => h.dia_semana).HasColumnName("dia_semana");

            // bloqueo_agenda
            modelBuilder.Entity<bloqueo_agenda>()
                .Property(b => b.motivo).HasMaxLength(200);

            // paciente
            modelBuilder.Entity<paciente>()
                .Property(p => p.documento).HasMaxLength(30);
            modelBuilder.Entity<paciente>()
                .Property(p => p.nombres).HasMaxLength(100);
            modelBuilder.Entity<paciente>()
                .Property(p => p.apellidos).HasMaxLength(100);
            modelBuilder.Entity<paciente>()
                .Property(p => p.telefono).HasMaxLength(30);
            modelBuilder.Entity<paciente>()
                .Property(p => p.email).HasMaxLength(120);
            modelBuilder.Entity<paciente>()
                .Property(p => p.direccion).HasMaxLength(200);

            // responsable
            modelBuilder.Entity<responsable>()
                .Property(r => r.documento).HasMaxLength(30);
            modelBuilder.Entity<responsable>()
                .Property(r => r.nombres).HasMaxLength(100);
            modelBuilder.Entity<responsable>()
                .Property(r => r.apellidos).HasMaxLength(100);
            modelBuilder.Entity<responsable>()
                .Property(r => r.telefono).HasMaxLength(30);

            // paciente_responsable
            modelBuilder.Entity<paciente_responsable>()
                .Property(pr => pr.parentesco).HasMaxLength(30);

            // cita
            modelBuilder.Entity<cita>()
                .Property(c => c.origen).HasMaxLength(20).HasDefaultValue("WEB");
            modelBuilder.Entity<cita>()
                .Property(c => c.estado).HasMaxLength(20);

            // recordatorio_cita
            modelBuilder.Entity<recordatorio_cita>()
                .Property(r => r.canal).HasMaxLength(15);
            modelBuilder.Entity<recordatorio_cita>()
                .Property(r => r.estado).HasMaxLength(15);

            // historia_clinica
            modelBuilder.Entity<historia_clinica>()
                .Property(h => h.activo).HasDefaultValue(true);

            // consulta
            modelBuilder.Entity<consulta>()
                .Property(c => c.motivo_consulta).HasMaxLength(250);

            // diagnostico
            modelBuilder.Entity<diagnostico>()
                .Property(d => d.codigo_cie).HasMaxLength(20);

            // odontograma_registro
            modelBuilder.Entity<odontograma_registro>()
                .Property(o => o.pieza_fdi).HasMaxLength(4);
            modelBuilder.Entity<odontograma_registro>()
                .Property(o => o.zona_cara).HasMaxLength(20);
            modelBuilder.Entity<odontograma_registro>()
                .Property(o => o.estado_pieza).HasMaxLength(30);
            modelBuilder.Entity<odontograma_registro>()
                .Property(o => o.color_hex).HasMaxLength(7);
            modelBuilder.Entity<odontograma_registro>()
                .Property(o => o.prioridad).HasMaxLength(15).HasDefaultValue("PROGRAMAR");

            // tratamiento
            modelBuilder.Entity<tratamiento>()
                .Property(t => t.subtotal).HasColumnType("numeric(10,2)").HasDefaultValue(0m);
            modelBuilder.Entity<tratamiento>()
                .Property(t => t.porcentaje_desc).HasColumnType("numeric(5,2)").HasDefaultValue(0m);
            modelBuilder.Entity<tratamiento>()
                .Property(t => t.descuento).HasColumnType("numeric(10,2)").HasDefaultValue(0m);
            modelBuilder.Entity<tratamiento>()
                .Property(t => t.total_a_pagar).HasColumnType("numeric(10,2)").HasDefaultValue(0m);
            modelBuilder.Entity<tratamiento>()
                .Property(t => t.estado).HasMaxLength(20).HasDefaultValue("PENDIENTE");

            // detalle_tratamiento
            modelBuilder.Entity<detalle_tratamiento>()
                .Property(d => d.precio_unitario).HasColumnType("numeric(10,2)").HasDefaultValue(0m);
            modelBuilder.Entity<detalle_tratamiento>()
                .Property(d => d.descuento_item).HasColumnType("numeric(10,2)").HasDefaultValue(0m);
            modelBuilder.Entity<detalle_tratamiento>()
                .Property(d => d.subtotal_linea).HasColumnType("numeric(10,2)").HasDefaultValue(0m);

            // pago
            modelBuilder.Entity<pago>()
                .Property(p => p.monto).HasColumnType("numeric(10,2)");
            modelBuilder.Entity<pago>()
                .Property(p => p.metodo_pago).HasMaxLength(20);

            // auditoria
            modelBuilder.Entity<auditoria>()
                .Property(a => a.accion).HasMaxLength(60);
            modelBuilder.Entity<auditoria>()
                .Property(a => a.entidad).HasMaxLength(60);
            modelBuilder.Entity<auditoria>()
                .Property(a => a.detalle).HasMaxLength(500);

            modelBuilder.Entity<archivo_paciente>()
                .HasIndex(a => a.ruta_storage).IsUnique();
            modelBuilder.Entity<archivo_paciente>()
                .Property(a => a.creado_en).HasDefaultValueSql("CURRENT_TIMESTAMP");

            #endregion

            #region Configuración de Relaciones y Llaves Foráneas

            // usuario -> rol (many-to-one)
            modelBuilder.Entity<usuario>()
                .HasOne(u => u.rol_navigation)
                .WithMany()
                .HasForeignKey(u => u.id_rol)
                .OnDelete(DeleteBehavior.Restrict);

            // usuario -> empleado (one-to-zero)
            modelBuilder.Entity<empleado>()
                .HasOne(e => e.usuario_navigation)
                .WithMany()
                .HasForeignKey(e => e.id_usuario)
                .OnDelete(DeleteBehavior.SetNull);

            // usuario -> paciente (one-to-zero)
            modelBuilder.Entity<paciente>()
                .HasOne(p => p.usuario_navigation)
                .WithMany()
                .HasForeignKey(p => p.id_usuario)
                .OnDelete(DeleteBehavior.SetNull);

            // usuario -> responsable (one-to-zero)
            modelBuilder.Entity<responsable>()
                .HasOne(r => r.usuario_navigation)
                .WithMany()
                .HasForeignKey(r => r.id_usuario)
                .OnDelete(DeleteBehavior.SetNull);

            // especialidad -> odontologo (many-to-one)
            modelBuilder.Entity<odontologo>()
                .HasOne(o => o.especialidad_navigation)
                .WithMany()
                .HasForeignKey(o => o.id_especialidad)
                .OnDelete(DeleteBehavior.Restrict);

            // usuario -> odontologo (one-to-zero)
            modelBuilder.Entity<odontologo>()
                .HasOne(o => o.usuario_navigation)
                .WithMany()
                .HasForeignKey(o => o.id_usuario)
                .OnDelete(DeleteBehavior.SetNull);

            // paciente -> cita (many-to-one)
            modelBuilder.Entity<cita>()
                .HasOne(c => c.paciente_navigation)
                .WithMany()
                .HasForeignKey(c => c.id_paciente)
                .OnDelete(DeleteBehavior.Cascade);

            // odontologo -> cita (many-to-one)
            modelBuilder.Entity<cita>()
                .HasOne(c => c.odontologo_navigation)
                .WithMany()
                .HasForeignKey(c => c.id_odontologo)
                .OnDelete(DeleteBehavior.Restrict);

            // servicio -> cita (many-to-one)
            modelBuilder.Entity<cita>()
                .HasOne(c => c.servicio_navigation)
                .WithMany()
                .HasForeignKey(c => c.id_servicio)
                .OnDelete(DeleteBehavior.Restrict);

            // responsable -> cita (optional)
            modelBuilder.Entity<cita>()
                .HasOne(c => c.responsable_reserva_navigation)
                .WithMany()
                .HasForeignKey(c => c.id_responsable_reserva)
                .OnDelete(DeleteBehavior.SetNull);

            // cita -> recordatorio_cita (one-to-many)
            modelBuilder.Entity<recordatorio_cita>()
                .HasOne(r => r.cita_navigation)
                .WithMany()
                .HasForeignKey(r => r.id_cita)
                .OnDelete(DeleteBehavior.Cascade);

            // paciente -> historia_clinica (one-to-one)
            modelBuilder.Entity<historia_clinica>()
                .HasOne(h => h.paciente_navigation)
                .WithOne()
                .HasForeignKey<historia_clinica>(h => h.id_paciente)
                .OnDelete(DeleteBehavior.Cascade);

            // cita -> consulta (one-to-one)
            modelBuilder.Entity<consulta>()
                .HasOne(c => c.cita_navigation)
                .WithOne()
                .HasForeignKey<consulta>(c => c.id_cita)
                .OnDelete(DeleteBehavior.Cascade);

            // historia_clinica -> consulta (many-to-one)
            modelBuilder.Entity<consulta>()
                .HasOne(c => c.historia_clinica_navigation)
                .WithMany()
                .HasForeignKey(c => c.id_historia_clinica)
                .OnDelete(DeleteBehavior.Restrict);

            // odontologo -> consulta (many-to-one)
            modelBuilder.Entity<consulta>()
                .HasOne(c => c.odontologo_navigation)
                .WithMany()
                .HasForeignKey(c => c.id_odontologo)
                .OnDelete(DeleteBehavior.Restrict);

            // consulta -> diagnostico (one-to-many)
            modelBuilder.Entity<diagnostico>()
                .HasOne(d => d.consulta_navigation)
                .WithMany()
                .HasForeignKey(d => d.id_consulta)
                .OnDelete(DeleteBehavior.Cascade);

            // historia_clinica -> odontograma_registro (one-to-many)
            modelBuilder.Entity<odontograma_registro>()
                .HasOne(o => o.historia_clinica_navigation)
                .WithMany()
                .HasForeignKey(o => o.id_historia_clinica)
                .OnDelete(DeleteBehavior.Cascade);

            // consulta -> odontograma_registro (optional)
            modelBuilder.Entity<odontograma_registro>()
                .HasOne(o => o.consulta_navigation)
                .WithMany()
                .HasForeignKey(o => o.id_consulta)
                .OnDelete(DeleteBehavior.SetNull);

            // consulta -> tratamiento (one-to-one)
            modelBuilder.Entity<tratamiento>()
                .HasOne(t => t.cita_navigation)
                .WithOne()
                .HasForeignKey<tratamiento>(t => t.id_consulta)
                .OnDelete(DeleteBehavior.Restrict);

            // paciente -> tratamiento (many-to-one)
            modelBuilder.Entity<tratamiento>()
                .HasOne(t => t.paciente_navigation)
                .WithMany()
                .HasForeignKey(t => t.id_paciente)
                .OnDelete(DeleteBehavior.Restrict);

            // tratamiento -> detalle_tratamiento (one-to-many)
            modelBuilder.Entity<detalle_tratamiento>()
                .HasOne(d => d.tratamiento_navigation)
                .WithMany()
                .HasForeignKey(d => d.id_tratamiento)
                .OnDelete(DeleteBehavior.Cascade);

            // servicio -> detalle_tratamiento (many-to-one)
            modelBuilder.Entity<detalle_tratamiento>()
                .HasOne(d => d.servicio_navigation)
                .WithMany()
                .HasForeignKey(d => d.id_servicio)
                .OnDelete(DeleteBehavior.Restrict);

            // tratamiento -> pago (one-to-many)
            modelBuilder.Entity<pago>()
                .HasOne(p => p.tratamiento_navigation)
                .WithMany()
                .HasForeignKey(p => p.id_tratamiento)
                .OnDelete(DeleteBehavior.Restrict);

            // usuario -> pago (optional)
            modelBuilder.Entity<pago>()
                .HasOne(p => p.usuario_navigation)
                .WithMany()
                .HasForeignKey(p => p.id_usuario)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<archivo_paciente>()
                .HasOne(a => a.paciente_navigation).WithMany()
                .HasForeignKey(a => a.id_paciente).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<archivo_paciente>()
                .HasOne(a => a.usuario_subida_navigation).WithMany()
                .HasForeignKey(a => a.id_usuario_subida).OnDelete(DeleteBehavior.Restrict);

            #endregion

            #region Configuración de Índices

            // Índice en cita: id_odontologo + fecha_hora_inicio
            modelBuilder.Entity<cita>()
                .HasIndex(c => new { c.id_odontologo, c.fecha_hora_inicio })
                .HasDatabaseName("idx_cita_odontologo_fecha");

            // Índice en cita: id_paciente
            modelBuilder.Entity<cita>()
                .HasIndex(c => c.id_paciente)
                .HasDatabaseName("idx_cita_paciente");

            // Índice en recordatorio_cita: estado + programado_para
            modelBuilder.Entity<recordatorio_cita>()
                .HasIndex(r => new { r.estado, r.programado_para })
                .HasDatabaseName("idx_recordatorio_pendiente");

            // Índice en odontograma_registro: id_historia_clinica + pieza_fdi + fecha_registro
            modelBuilder.Entity<odontograma_registro>()
                .HasIndex(o => new { o.id_historia_clinica, o.pieza_fdi, o.fecha_registro })
                .HasDatabaseName("idx_odontograma_historia_pieza");

            // Índice en pago: id_tratamiento
            modelBuilder.Entity<pago>()
                .HasIndex(p => p.id_tratamiento)
                .HasDatabaseName("idx_pago_tratamiento");

            // Índice en auditoria: fecha_hora
            modelBuilder.Entity<auditoria>()
                .HasIndex(a => a.fecha_hora)
                .HasDatabaseName("idx_auditoria_fecha");

            // Índice único en usuario: username
            modelBuilder.Entity<usuario>()
                .HasIndex(u => u.username)
                .IsUnique()
                .HasDatabaseName("idx_usuario_username_unique");

            // Índice único en usuario: email
            modelBuilder.Entity<usuario>()
                .HasIndex(u => u.email)
                .IsUnique()
                .HasDatabaseName("idx_usuario_email_unique");

            // Índice único en documento: paciente
            modelBuilder.Entity<paciente>()
                .HasIndex(p => p.documento)
                .IsUnique()
                .HasDatabaseName("idx_paciente_documento_unique");

            // Índice único en documento: responsable
            modelBuilder.Entity<responsable>()
                .HasIndex(r => r.documento)
                .IsUnique()
                .HasDatabaseName("idx_responsable_documento_unique");

            // Índice único en odontologo: matricula
            modelBuilder.Entity<odontologo>()
                .HasIndex(o => o.matricula)
                .IsUnique()
                .HasDatabaseName("idx_odontologo_matricula_unique");

            // Índice único en especialidad: nombre
            modelBuilder.Entity<especialidad>()
                .HasIndex(e => e.nombre)
                .IsUnique()
                .HasDatabaseName("idx_especialidad_nombre_unique");

            // Índice único en servicio: codigo
            modelBuilder.Entity<servicio>()
                .HasIndex(s => s.codigo)
                .IsUnique()
                .HasDatabaseName("idx_servicio_codigo_unique");

            // Índice único en usuario: auth_id
            modelBuilder.Entity<usuario>()
                .HasIndex(u => u.auth_id)
                .IsUnique()
                .HasDatabaseName("idx_usuario_auth_id_unique");

            #endregion

            #region Configuración de Check Constraints

            // Check constraint: paciente fecha_nacimiento <= hoy
            modelBuilder.Entity<paciente>()
                .HasCheckConstraint("chk_paciente_fecha_nacimiento", "fecha_nacimiento <= CURRENT_DATE");

            // Check constraint: hora_fin > hora_inicio en horario
            modelBuilder.Entity<horario>()
                .HasCheckConstraint("chk_horario_hora_fin", "hora_fin > hora_inicio");

            // Check constraint: bloqueo fecha_fin > fecha_inicio
            modelBuilder.Entity<bloqueo_agenda>()
                .HasCheckConstraint("chk_bloqueo_fecha", "fecha_fin > fecha_inicio");

            // Check constraint: diente FDI válido para dentición permanente o temporal
            modelBuilder.Entity<odontograma_registro>()
                .HasCheckConstraint("chk_pieza_fdi_valida", @"
                    ((tipo_denticion = 'PERMANENTE' AND pieza_fdi IN ('18','17','16','15','14','13','12','11','21','22','23','24','25','26','27','28','48','47','46','45','44','43','42','41','31','32','33','34','35','36','37','38')) OR
                     (tipo_denticion = 'TEMPORAL' AND pieza_fdi IN ('55','54','53','52','51','61','62','63','64','65','85','84','83','82','81','71','72','73','74','75')))");

            // Check constraint: zona_cara válida
            modelBuilder.Entity<odontograma_registro>()
                .HasCheckConstraint("chk_odontograma_zona_cara", @"
                    (zona_cara IN ('GENERAL','VESTIBULAR','PALATINA','LINGUAL','MESIAL','DISTAL','OCLUSAL'))");

            // Check constraint: estado_pieza válido
            modelBuilder.Entity<odontograma_registro>()
                .HasCheckConstraint("chk_odontograma_estado", @"
                    (estado_pieza IN ('SANO','CARIES','RESTAURADO','EN_TRATAMIENTO','ENDODONCIA','CORONA','EXTRACCION','AUSENTE','SELLANTE'))");

            // Check constraint: color_hex formato
            modelBuilder.Entity<odontograma_registro>()
                .HasCheckConstraint("chk_odontograma_color_hex", "color_hex ~ '^#[0-9A-Fa-f]{6}$'");

            // Check constraint: tipo_denticion válido
            modelBuilder.Entity<odontograma_registro>()
                .HasCheckConstraint("chk_odontograma_tipo_denticion", @"
                    (tipo_denticion IN ('PERMANENTE','TEMPORAL'))");

            // Check constraint: paciente es_menor lógico
            modelBuilder.Entity<paciente>()
                .HasCheckConstraint("chk_paciente_es_menor", "es_menor IN (TRUE, FALSE)");

            // Check constraint: tratamiento porcentaje_desc 0-100
            modelBuilder.Entity<tratamiento>()
                .HasCheckConstraint("chk_tratamiento_porcentaje_desc", "porcentaje_desc BETWEEN 0 AND 100");

            // Check constraint: tratamiento descuento <= subtotal
            modelBuilder.Entity<tratamiento>()
                .HasCheckConstraint("chk_tratamiento_descuento", "descuento <= subtotal");

            // Check constraint: tratamiento total_a_pagar = subtotal - descuento
            modelBuilder.Entity<tratamiento>()
                .HasCheckConstraint("chk_tratamiento_total", "total_a_pagar = subtotal - descuento");

            // Check constraint: detalle cantidad > 0
            modelBuilder.Entity<detalle_tratamiento>()
                .HasCheckConstraint("chk_detalle_cantidad", "cantidad > 0");

            // Check constraint: detalle precio_unitario >= 0
            modelBuilder.Entity<detalle_tratamiento>()
                .HasCheckConstraint("chk_detalle_precio", "precio_unitario >= 0");

            // Check constraint: detalle descuento_item <= precio * cantidad
            modelBuilder.Entity<detalle_tratamiento>()
                .HasCheckConstraint("chk_detalle_descuento", "descuento_item <= precio_unitario * cantidad");
            modelBuilder.Entity<detalle_tratamiento>()
                .HasCheckConstraint("chk_detalle_subtotal_linea", "subtotal_linea = (precio_unitario * cantidad) - descuento_item");

            // Check constraint: metodo_pago válido
            modelBuilder.Entity<pago>()
                .HasCheckConstraint("chk_pago_metodo", "metodo_pago IN ('EFECTIVO','QR','TRANSFERENCIA','TARJETA')");

            // Check constraint: pago monto > 0
            modelBuilder.Entity<pago>()
                .HasCheckConstraint("chk_pago_monto", "monto > 0");

            // Check constraint: cita fecha_fin > fecha_inicio
            modelBuilder.Entity<cita>()
                .HasCheckConstraint("chk_cita_fechas", "fecha_hora_fin > fecha_hora_inicio");

            // Check constraint: cita estado válido
            modelBuilder.Entity<cita>()
                .HasCheckConstraint("chk_cita_estado", "estado IN ('PENDIENTE','CONFIRMADA','EN ESPERA','EN ATENCIÓN','FINALIZADA','CANCELADA','NO ASISTIÓ')");

            // Check constraint: responsable telefono no nulo
            modelBuilder.Entity<responsable>()
                .HasCheckConstraint("chk_responsable_telefono", "telefono IS NOT NULL AND telefono <> ''");

            #endregion

            Console.WriteLine("OnModelCreating completado exitosamente");
        }
    }
}
