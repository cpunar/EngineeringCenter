using EngineeringCenter.Application.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Infrastructure.Persistence
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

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

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
            base.OnModelCreating(modelBuilder);
        }
    }
}
