using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Tenancy;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace EngineeringCenter.Infrastructure.Persistence
{
    public class AppDbContext : DbContext
    {
        private readonly ITenantProvider _tenant;

        public AppDbContext(DbContextOptions<AppDbContext> options, ITenantProvider tenant) : base(options)
        {
            _tenant = tenant;
        }

        // Read by the query filters below. EF re-evaluates it for every query.
        private int? CurrentOrganizationId => _tenant.OrganizationId;

        public DbSet<Organization> Organizations => Set<Organization>();
        public DbSet<Department> Departments => Set<Department>();
        public DbSet<DeviceType> DeviceTypes => Set<DeviceType>();
        public DbSet<Brand> Brands => Set<Brand>();
        public DbSet<Company> Companies => Set<Company>();
        public DbSet<Building> Buildings => Set<Building>();
        public DbSet<Room> Rooms => Set<Room>();
        public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();
        public DbSet<Device> Devices => Set<Device>();
        public DbSet<Document> Documents => Set<Document>();
        public DbSet<User> Users => Set<User>();
        public DbSet<UserDepartment> UserDepartments => Set<UserDepartment>();
        public DbSet<CompanyContact> CompanyContacts => Set<CompanyContact>();
        public DbSet<Contract> Contracts => Set<Contract>();
        public DbSet<ContractDevice> ContractDevices => Set<ContractDevice>();
        public DbSet<DeviceTypePart> DeviceTypeParts => Set<DeviceTypePart>();
        public DbSet<MaintenanceEvent> MaintenanceEvents => Set<MaintenanceEvent>();
        public DbSet<StoreItem> StoreItems => Set<StoreItem>();
        public DbSet<StoreItemDocument> StoreItemDocuments => Set<StoreItemDocument>();
        public DbSet<SupplyRequest> SupplyRequests => Set<SupplyRequest>();
        public DbSet<SupplyRequestLog> SupplyRequestLogs => Set<SupplyRequestLog>();
        public DbSet<Team> Teams => Set<Team>();
        public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
        public DbSet<DeviceTechnicianAssignment> DeviceTechnicianAssignments => Set<DeviceTechnicianAssignment>();
        public DbSet<FaultReport> FaultReports => Set<FaultReport>();
        public DbSet<Notification> Notifications => Set<Notification>();
        public DbSet<Part> Parts => Set<Part>();
        public DbSet<PartSerial> PartSerials => Set<PartSerial>();
        public DbSet<StockMovement> StockMovements => Set<StockMovement>();
        public DbSet<FaultyPartRecord> FaultyPartRecords => Set<FaultyPartRecord>();
        public DbSet<PartRequest> PartRequests => Set<PartRequest>();
        public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();
        public DbSet<VendorClient> VendorClients => Set<VendorClient>();
        public DbSet<JobType> JobTypes => Set<JobType>();
        public DbSet<VendorSettings> VendorSettings => Set<VendorSettings>();
        public DbSet<Ticket> Tickets => Set<Ticket>();
        public DbSet<TicketEvent> TicketEvents => Set<TicketEvent>();
        public DbSet<TicketReport> TicketReports => Set<TicketReport>();
        public DbSet<MaintenancePlan> MaintenancePlans => Set<MaintenancePlan>();
        public DbSet<VendorHospitalLink> VendorHospitalLinks => Set<VendorHospitalLink>();

        // Adds an audit row to the current unit of work. It is saved by the caller's own
        // SaveChanges, so the change and its audit row succeed or fail together.
        public void Audit(string? actor, string action, string entityType, object? entityId, string? details = null)
        {
            AuditLogs.Add(new AuditLog
            {
                ActorUsername = actor, Action = action, EntityType = entityType,
                EntityId = entityId?.ToString(), Details = details
            });
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
            base.OnModelCreating(modelBuilder);

            // Every table that implements ITenantEntity gets the same two rules.
            var method = typeof(AppDbContext).GetMethod(nameof(ConfigureTenant), BindingFlags.NonPublic | BindingFlags.Instance)!;
            foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                         .Where(t => typeof(ITenantEntity).IsAssignableFrom(t.ClrType))
                         .Select(t => t.ClrType)
                         .ToList())
            {
                method.MakeGenericMethod(entityType).Invoke(this, new object[] { modelBuilder });
            }
        }

        private void ConfigureTenant<T>(ModelBuilder modelBuilder) where T : class, ITenantEntity
        {
            // Rule 1: a request only ever sees rows of its own organization.
            // No organization on the request = no rows (fails closed).
            modelBuilder.Entity<T>().HasQueryFilter(e =>
                CurrentOrganizationId != null && e.OrganizationId == CurrentOrganizationId);

            // Rule 2: every row points at a real organization.
            modelBuilder.Entity<T>()
                .HasOne<Organization>()
                .WithMany()
                .HasForeignKey(e => e.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
        }

        // New rows are stamped with the current organization automatically.
        private void StampOrganization()
        {
            var orgId = _tenant.OrganizationId;
            if (orgId == null) return;

            foreach (var entry in ChangeTracker.Entries<ITenantEntity>())
            {
                if (entry.State == EntityState.Added && entry.Entity.OrganizationId == null)
                    entry.Entity.OrganizationId = orgId;
            }
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            StampOrganization();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            StampOrganization();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
    }
}
