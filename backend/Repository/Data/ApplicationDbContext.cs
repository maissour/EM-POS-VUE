using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Repository.Data;

/// <summary>
/// EF Core context: registers the tables and their configuration.
/// Migrations live in this project (Repository/Migrations).
/// </summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<PurchasesInvoice> PurchasesInvoices => Set<PurchasesInvoice>();
    public DbSet<BatchDetail> BatchDetails => Set<BatchDetail>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<TransactionLine> TransactionLines => Set<TransactionLine>();
    public DbSet<BatchTransaction> BatchTransactions => Set<BatchTransaction>();
    public DbSet<ClientPayment> ClientPayments => Set<ClientPayment>();
    public DbSet<ServiceTicket> ServiceTickets => Set<ServiceTicket>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite has no native date type and returns DateTimeKind.Unspecified.
        // All dates in this app are UTC, so mark them as such when reading.
        // (Applies to DateTime? properties as well.)
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.HasKey(u => u.Id);
            e.Property(u => u.FullName).IsRequired().HasMaxLength(100);
            e.Property(u => u.Email).IsRequired().HasMaxLength(256);
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.PasswordHash).IsRequired().HasMaxLength(512);
            e.Property(u => u.PhoneNumber).HasMaxLength(20);
            e.Property(u => u.NationalIdentityNumber).HasMaxLength(20);
            e.Property(u => u.ImgProfile).HasMaxLength(500);
        });

        modelBuilder.Entity<Role>(e =>
        {
            e.ToTable("Roles");
            e.HasKey(r => r.Id);
            e.Property(r => r.Code).IsRequired().HasMaxLength(50);
            e.HasIndex(r => r.Code).IsUnique();
            e.Property(r => r.Description).IsRequired().HasMaxLength(200);

            e.HasData(
                new Role { Id = 1, Code = RoleCodes.Admin, Description = "Administrator" },
                new Role { Id = 2, Code = RoleCodes.User, Description = "Standard user" },
                new Role { Id = 3, Code = RoleCodes.SuperAdmin, Description = "Super administrator" });
        });

        modelBuilder.Entity<UserRole>(e =>
        {
            e.ToTable("UserRoles");
            e.HasKey(ur => ur.Id);
            e.HasIndex(ur => new { ur.UserId, ur.RoleId }).IsUnique();

            e.HasOne(ur => ur.User)
                .WithMany(u => u.UserRoles)
                .HasForeignKey(ur => ur.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(ur => ur.Role)
                .WithMany(r => r.UserRoles)
                .HasForeignKey(ur => ur.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.ToTable("RefreshTokens");
            e.HasKey(t => t.Id);
            e.Property(t => t.TokenHash).IsRequired().HasMaxLength(64);
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.Property(t => t.FamilyId).IsRequired().HasMaxLength(32);
            e.HasIndex(t => t.FamilyId);
            e.Property(t => t.ReplacedByTokenHash).HasMaxLength(64);
            e.Property(t => t.RevokedReason).HasMaxLength(50);
            e.Property(t => t.CreatedByIp).HasMaxLength(45);
            e.Property(t => t.UserAgent).HasMaxLength(512);

            e.HasOne(t => t.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PasswordResetToken>(e =>
        {
            e.ToTable("PasswordResetTokens");
            e.HasKey(t => t.Id);
            e.Property(t => t.TokenHash).IsRequired().HasMaxLength(64);
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => t.UserId);
            e.Property(t => t.CreatedByIp).HasMaxLength(45);

            e.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Supplier>(e =>
        {
            e.ToTable("Suppliers");
            e.HasKey(s => s.Id);
            e.Property(s => s.Name).IsRequired().HasMaxLength(150);
            e.HasIndex(s => s.Name);
            e.Property(s => s.Address).IsRequired().HasMaxLength(250);
            e.Property(s => s.Phone).IsRequired().HasMaxLength(20);
            e.Property(s => s.Email).IsRequired().HasMaxLength(256);
            e.Property(s => s.RegistrationNumber).IsRequired().HasMaxLength(30);
            e.Property(s => s.TaxNumber).IsRequired().HasMaxLength(15);
            e.Property(s => s.StatisticalIdentificationNumber).IsRequired().HasMaxLength(15);
            e.Property(s => s.ContactName).HasMaxLength(100);
            e.Property(s => s.Notes).HasMaxLength(500);
            e.PrimitiveCollection(s => s.Categories).IsRequired(); // stored as a JSON array
        });

        modelBuilder.Entity<Client>(e =>
        {
            e.ToTable("Clients");
            e.HasKey(c => c.Id);
            e.Property(c => c.Name).IsRequired().HasMaxLength(150);
            e.HasIndex(c => c.Name);
            e.Property(c => c.Address).IsRequired().HasMaxLength(250);
            e.Property(c => c.Phone).IsRequired().HasMaxLength(20);
            e.Property(c => c.Email).IsRequired().HasMaxLength(256);
            e.Property(c => c.RegistrationNumber).IsRequired().HasMaxLength(30);
            e.Property(c => c.TaxNumber).IsRequired().HasMaxLength(15);
            e.Property(c => c.StatisticalIdentificationNumber).IsRequired().HasMaxLength(15);
            e.Property(c => c.CreditLimit).HasPrecision(18, 2);
            e.Property(c => c.Notes).HasMaxLength(500);
        });

        modelBuilder.Entity<Product>(e =>
        {
            e.ToTable("Products");
            e.HasKey(p => p.Id);
            e.Property(p => p.Description).IsRequired().HasMaxLength(150);
            e.HasIndex(p => p.Description);
            e.Property(p => p.Reference).IsRequired().HasMaxLength(50);
            e.Property(p => p.BarCode).HasMaxLength(14);
            e.HasIndex(p => p.BarCode).IsUnique(); // SQLite allows several NULLs in a unique index
            e.Property(p => p.Category).IsRequired().HasMaxLength(30);
            e.Property(p => p.RetailSellPrice).HasPrecision(18, 2);
            e.Property(p => p.PurchasePrice).HasPrecision(18, 2);
            e.Property(p => p.StockLevel).HasPrecision(18, 3);
            e.Property(p => p.MinStockLevel).HasPrecision(18, 3);
        });

        modelBuilder.Entity<PurchasesInvoice>(e =>
        {
            e.ToTable("PurchasesInvoices");
            e.HasKey(i => i.Id);
            e.HasIndex(i => i.InvoiceNumber).IsUnique();
            e.HasIndex(i => i.BusinessPartnerId);
            e.Property(i => i.BusinessPartnerName).IsRequired().HasMaxLength(150);
            e.Property(i => i.BusinessPartnerPhone).IsRequired().HasMaxLength(20);
            e.Property(i => i.BusinessPartnerAddress).IsRequired().HasMaxLength(250);
            e.Property(i => i.BusinessPartnerRegistrationNumber).IsRequired().HasMaxLength(30);
            e.Property(i => i.Reference).HasMaxLength(50);
            e.Property(i => i.TotalAmount).HasPrecision(18, 2);
            e.Property(i => i.PaidAmount).HasPrecision(18, 2);

            // A supplier with purchases cannot be deleted (suppliers are set inactive instead).
            e.HasOne<Supplier>()
                .WithMany()
                .HasForeignKey(i => i.BusinessPartnerId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany(i => i.BatchDetails)
                .WithOne()
                .HasForeignKey(b => b.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BatchDetail>(e =>
        {
            e.ToTable("BatchDetails");
            e.HasKey(b => b.Id);
            e.HasIndex(b => b.ProductId);
            e.Property(b => b.ProductName).IsRequired().HasMaxLength(150);
            e.Property(b => b.ProductBarCode).HasMaxLength(14);
            e.Property(b => b.ProductRetailSellPrice).HasPrecision(18, 2);
            e.Property(b => b.ProductPurchasePrice).HasPrecision(18, 2);
            e.Property(b => b.ProductQuantity).HasPrecision(18, 3);
            e.Property(b => b.ProductStockLevel).HasPrecision(18, 3);

            e.HasOne<Product>()
                .WithMany()
                .HasForeignKey(b => b.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Transaction>(e =>
        {
            e.ToTable("Transactions");
            e.HasKey(t => t.Id);
            e.HasIndex(t => new { t.BusinessDay, t.TransactionNumber }).IsUnique();
            e.HasIndex(t => t.CreatedAt);
            e.HasIndex(t => t.ClientId);
            e.Property(t => t.ClientName).HasMaxLength(150);
            e.Property(t => t.CashierName).IsRequired().HasMaxLength(100);
            e.Property(t => t.TotalAmount).HasPrecision(18, 2);
            e.Property(t => t.ReceivedAmount).HasPrecision(18, 2);

            e.HasOne<Client>()
                .WithMany()
                .HasForeignKey(t => t.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany(t => t.Lines)
                .WithOne()
                .HasForeignKey(l => l.TransactionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TransactionLine>(e =>
        {
            e.ToTable("TransactionLines");
            e.HasKey(l => l.Id);
            e.HasIndex(l => l.ProductId);
            e.Property(l => l.ProductName).IsRequired().HasMaxLength(150);
            e.Property(l => l.ProductBarCode).HasMaxLength(14);
            e.Property(l => l.SellPrice).HasPrecision(18, 2);
            e.Property(l => l.Quantity).HasPrecision(18, 3);
            e.Property(l => l.Total).HasPrecision(18, 2);

            e.HasOne<Product>()
                .WithMany()
                .HasForeignKey(l => l.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BatchTransaction>(e =>
        {
            e.ToTable("BatchTransactions");
            e.HasKey(bt => new { bt.TransactionId, bt.BatchDetailId });
            e.Property(bt => bt.Quantity).HasPrecision(18, 3);
            e.Property(bt => bt.SellPrice).HasPrecision(18, 2);

            e.HasOne(bt => bt.Transaction)
                .WithMany(t => t.BatchTransaction)
                .HasForeignKey(bt => bt.TransactionId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(bt => bt.BatchDetail)
                .WithMany(b => b.BatchTransaction)
                .HasForeignKey(bt => bt.BatchDetailId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ClientPayment>(e =>
        {
            e.ToTable("ClientPayments");
            e.HasKey(p => p.Id);
            e.HasIndex(p => p.ClientId);
            e.Property(p => p.Amount).HasPrecision(18, 2);
            e.Property(p => p.CashierName).IsRequired().HasMaxLength(100);

            e.HasOne<Client>()
                .WithMany()
                .HasForeignKey(p => p.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ServiceTicket>(e =>
        {
            e.ToTable("ServiceTickets");
            e.HasKey(s => s.Id);
            e.HasIndex(s => s.Status);
            e.HasIndex(s => s.ClientId);
            e.Property(s => s.CustomerName).IsRequired().HasMaxLength(150);
            e.Property(s => s.CustomerPhone).IsRequired().HasMaxLength(20);
            e.Property(s => s.Device).IsRequired().HasMaxLength(150);
            e.Property(s => s.Problem).IsRequired().HasMaxLength(500);
            e.Property(s => s.Notes).HasMaxLength(500);
            e.Property(s => s.Price).HasPrecision(18, 2);
            e.Property(s => s.Deposit).HasPrecision(18, 2);
            e.Property(s => s.PaidAtPickup).HasPrecision(18, 2);
            e.Property(s => s.ReceivedByName).IsRequired().HasMaxLength(100);
            e.Property(s => s.DeliveredByName).HasMaxLength(100);

            e.HasOne<Client>()
                .WithMany()
                .HasForeignKey(s => s.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
