using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;



// 文件职责：数据库访问上下文：配置 SQLite 数据库文件、数据表名称和时间索引，是数据包与日志持久化的入口。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Database
{
    
    // 类型说明：Entity Framework Core 数据库上下文；把 DbPacket 和 DbLog 映射到 SQLite 的 packets 与 log 表。
    public class StellarDBC : DbContext
    {
        private const string _connectionString = "Data Source=data.db";

        // 成员说明：数据包表访问集合：EF Core 通过此 DbSet 查询/写入 SQLite 的 packets 表。
        public DbSet<DbPacket> Packets { get; set; }
        // 成员说明：日志表访问集合：EF Core 通过此 DbSet 查询/写入 SQLite 的 log 表。
        public DbSet<DbLog> Log { get; set; }

        
        
        // 代码作用：创建数据库上下文时确保 SQLite 数据库及模型对应的表已经存在。
        // 软件位置：该成员归属「数据库访问上下文：配置 SQLite 数据库文件、数据表名称和时间索引，是数据包与日志持久化的入口。」组件，是该组件在软件运行流程中的具体实现。
        public StellarDBC()
        {
            Database.EnsureCreated();
        }

        
        
        // 代码作用：配置 EF Core 使用本地 data.db SQLite 文件，并启用敏感数据日志以便开发诊断。
        // 软件位置：该成员归属「数据库访问上下文：配置 SQLite 数据库文件、数据表名称和时间索引，是数据包与日志持久化的入口。」组件，是该组件在软件运行流程中的具体实现。
        protected override void OnConfiguring(DbContextOptionsBuilder options)
            => options
            .UseSqlite(_connectionString)
            .EnableSensitiveDataLogging();

        
        
        // 代码作用：定义实体到数据库表的映射名称，并为数据包与日志的 CreatedAt 字段建立索引以加快按时间筛选。
        // 软件位置：该成员归属「数据库访问上下文：配置 SQLite 数据库文件、数据表名称和时间索引，是数据包与日志持久化的入口。」组件，是该组件在软件运行流程中的具体实现。
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<DbPacket>().ToTable("packets");
            modelBuilder.Entity<DbPacket>().HasIndex(c => c.CreatedAt);
            modelBuilder.Entity<DbLog>().ToTable("log");
            modelBuilder.Entity<DbLog>().HasIndex(m => m.CreatedAt);
        }
    }
}
