using System;
using System.Data;
using System.Data.SqlClient;

namespace ECUS.Library
{
    public static class Data
    {
        // ==== KHAI BÁO CONNECT STRING NGAY TRONG CLASS ====
        // 1) Windows Authentication (khuyên dùng trong LAN/Domain)

        // Build CS an toàn từ Settings (giữ nguyên logic lấy server/database từ Settings)
        private static string BuildConnectionString()
        {
            var sv = (Properties.Settings.Default.server ?? string.Empty).Trim();
            var db = (Properties.Settings.Default.database ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(sv))
                throw new InvalidOperationException("Chưa cấu hình 'server' trong Settings.");
            if (string.IsNullOrWhiteSpace(db))
                throw new InvalidOperationException("Chưa cấu hình 'database' trong Settings.");

            var csb = new SqlConnectionStringBuilder
            {
                DataSource = sv,               // ví dụ: DESKTOP-LGS5T2O\SQL2019
                InitialCatalog = db,
                IntegratedSecurity = true,     // Trusted_Connection=True
                TrustServerCertificate = true, // TrustServerCertificate=True
                // Encrypt = true,             // nếu cần
            };

            return csb.ToString();
        }

        // Nếu anh muốn vẫn giữ _cs như “hằng”, ta để nó là property tính động (không đổi logic sử dụng)
        private static string _cs => BuildConnectionString();

        private static SqlConnection CreateConnection() => new SqlConnection(_cs);

        // INSERT/UPDATE/DELETE
        public static int ExecuteNonQuery(string sql, CommandType type = CommandType.Text, params SqlParameter[] parameters)
        {
            using (var cn = CreateConnection())
            using (var cmd = new SqlCommand(sql, cn) { CommandType = type })
            {
                if (parameters?.Length > 0) cmd.Parameters.AddRange(parameters);
                cn.Open();
                return cmd.ExecuteNonQuery();
            }
        }

        // Lấy ô [0,0]
        public static object ExecuteScalar(string sql, CommandType type = CommandType.Text, params SqlParameter[] parameters)
        {
            using (var cn = CreateConnection())
            using (var cmd = new SqlCommand(sql, cn) { CommandType = type })
            {
                if (parameters?.Length > 0) cmd.Parameters.AddRange(parameters);
                cn.Open();
                return cmd.ExecuteScalar();
            }
        }

        // Trả về DataTable (bind vào DataGridView)
        public static DataTable ExecuteDataTable(string sql, int timeoutSeconds,
            CommandType type = CommandType.Text, params SqlParameter[] parameters)
        {
            using (var cn = CreateConnection())
            using (var cmd = new SqlCommand(sql, cn) { CommandType = type, CommandTimeout = timeoutSeconds })
            {
                if (parameters?.Length > 0) cmd.Parameters.AddRange(parameters);
                using (var da = new SqlDataAdapter(cmd))
                {
                    var dt = new DataTable();
                    cn.Open();
                    da.Fill(dt);
                    return dt;
                }
            }
        }

        // Transaction cho nhiều lệnh 1 lúc
        public static void ExecuteInTransaction(Action<SqlConnection, SqlTransaction> work, IsolationLevel level = IsolationLevel.ReadCommitted)
        {
            using (var cn = CreateConnection())
            {
                cn.Open();
                using (var tx = cn.BeginTransaction(level))
                {
                    try
                    {
                        work(cn, tx);
                        tx.Commit();
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        // Helper tạo param nhanh
        public static SqlParameter P(string name, object value, SqlDbType type, int size = 0)
        {
            var p = new SqlParameter(name, type) { Value = value ?? DBNull.Value };
            if (size > 0) p.Size = size;
            return p;
        }
    }
}
