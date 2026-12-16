using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace ServiceDesk.Infrastructure
{
    /// <summary>Небольшой помощник для прямых ADO-запросов (SqlClient).</summary>
    public static class Sql
    {
        public static List<T> Query<T>(string sql, Func<SqlDataReader, T> map, params SqlParameter[] prms)
        {
            var list = new List<T>();
            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand(sql, cn))
            {
                cmd.CommandTimeout = 60;
                if (prms != null && prms.Length > 0)
                    cmd.Parameters.AddRange(prms);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        list.Add(map(r));
                }
            }
            return list;
        }

        public static List<T> Query<T>(string sql, Func<SqlDataReader, T> map)
        {
            return Query<T>(sql, map, null);
        }

        public static T Scalar<T>(string sql, params SqlParameter[] prms)
        {
            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand(sql, cn))
            {
                cmd.CommandTimeout = 60;
                if (prms != null && prms.Length > 0)
                    cmd.Parameters.AddRange(prms);
                object v = cmd.ExecuteScalar();
                if (v == null || v == DBNull.Value) return default(T);
                return (T)Convert.ChangeType(v, typeof(T));
            }
        }

        public static int Execute(string sql, params SqlParameter[] prms)
        {
            using (var cn = Db.OpenConnection())
            using (var cmd = new SqlCommand(sql, cn))
            {
                cmd.CommandTimeout = 60;
                if (prms != null && prms.Length > 0)
                    cmd.Parameters.AddRange(prms);
                return cmd.ExecuteNonQuery();
            }
        }

        // ---------------------- Чтение значений с учётом NULL ----------------------

        public static string GetString(SqlDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? null : r.GetString(i);
        }

        public static int GetInt(SqlDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i));
        }

        public static int? GetIntNull(SqlDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? (int?)null : Convert.ToInt32(r.GetValue(i));
        }

        public static bool GetBool(SqlDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return !r.IsDBNull(i) && Convert.ToBoolean(r.GetValue(i));
        }

        public static DateTime GetDateTime(SqlDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? DateTime.MinValue : Convert.ToDateTime(r.GetValue(i));
        }

        public static DateTime? GetDateTimeNull(SqlDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? (DateTime?)null : Convert.ToDateTime(r.GetValue(i));
        }

        public static long GetLong(SqlDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? 0 : Convert.ToInt64(r.GetValue(i));
        }

        // ---------------------- Параметры ----------------------

        public static SqlParameter P(string name, object value)
        {
            return new SqlParameter(name, value ?? DBNull.Value);
        }

        public static SqlParameter P(string name, SqlDbType type, object value)
        {
            var p = new SqlParameter(name, type);
            p.Value = value ?? DBNull.Value;
            return p;
        }
    }
}
