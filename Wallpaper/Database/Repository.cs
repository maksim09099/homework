using System.Data.Common;
using Microsoft.Data.Sqlite;
using MySql.Data.MySqlClient;

namespace Wallpaper;

public class Repository(string connectionString, bool local = false)
{
    public bool IsLocal => local;

    public static Repository Local(string? file = null)
    {
        file ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NashDecor", "catalog.db");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        if (!File.Exists(file))
        {
            // До завершения копирования другие экземпляры не увидят неполную базу.
            string temp = file + "." + Guid.NewGuid().ToString("N");
            try
            {
                using var stream = typeof(Repository).Assembly.GetManifestResourceStream("Wallpaper.Database.catalog.db")!;
                using (var output = File.Create(temp))
                    stream.CopyTo(output);
                File.Move(temp, file);
            }
            catch (IOException) when (File.Exists(file)) { }
            finally
            {
                File.Delete(temp);
            }
        }
        var settings = new SqliteConnectionStringBuilder
        {
            DataSource = file,
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true
        };
        return new Repository(settings.ToString(), true);
    }

    private DbConnection Connection() =>
        local ? new SqliteConnection(connectionString) : new MySqlConnection(connectionString);

    private static DbCommand Command(string sql, DbConnection db, DbTransaction? transaction = null)
    {
        var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = transaction;
        return cmd;
    }

    public static void Initialize(string server)
    {
        using var connection = new MySqlConnection(server);
        connection.Open();
        using var check = Command(
            "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='nash_decor'", connection);
        if (Convert.ToInt32(check.ExecuteScalar()) != 0)
            throw new InvalidOperationException("В nash_decor уже есть таблицы. Снимите флажок создания и подключитесь к существующей базе.");
        using var stream = typeof(Repository).Assembly.GetManifestResourceStream("Wallpaper.Database.setup.sql")!;
        using var reader = new StreamReader(stream);
        new MySqlScript(connection, reader.ReadToEnd()).Execute();
    }

    public List<ProductType> Types()
    {
        using var connection = Connection();
        connection.Open();
        using var command = Command("SELECT id,name FROM product_types ORDER BY name", connection);
        using var rows = command.ExecuteReader();
        var result = new List<ProductType>();
        while (rows.Read())
            result.Add(new ProductType(rows.GetInt32(0), rows.GetString(1)));
        return result;
    }

    public List<Product> Load(int? id = null)
    {
        const string sql = """
            SELECT p.id,p.article,t.id,t.name,p.name,p.partner_price,p.roll_width,
                   m.name,m.unit,pm.quantity,m.price,m.id,i.picture
            FROM products p
            LEFT JOIN wallpaper_images i ON i.product_id=p.id
            JOIN product_types t ON t.id=p.type_id
            LEFT JOIN product_materials pm ON pm.product_id=p.id
            LEFT JOIN materials m ON m.id=pm.material_id
            WHERE (@id IS NULL OR p.id=@id)
            ORDER BY p.id DESC,m.name
            """;
        using var connection = Connection();
        connection.Open();
        using var command = Command(sql, connection);
        command.Parameters.AddWithValue("@id", (object?)id ?? DBNull.Value);
        using var rows = command.ExecuteReader();
        var products = new Dictionary<int, Product>();
        while (rows.Read())
        {
            int key = rows.GetInt32(0);
            if (!products.TryGetValue(key, out var product))
            {
                var type = new ProductType(rows.GetInt32(2), rows.GetString(3));
                product = new Product(key, rows.GetString(1), type, rows.GetString(4),
                    rows.GetDecimal(5), rows.GetDecimal(6))
                { Photo = rows.IsDBNull(12) ? null : (byte[])rows.GetValue(12) };
                products.Add(key, product);
            }
            if (!rows.IsDBNull(7))
                product.Materials.Add(new Material(rows.GetInt32(11), rows.GetString(7), rows.GetString(8),
                    rows.GetDecimal(9), rows.GetDecimal(10)));
        }
        return products.Values.ToList();
    }

    public void Save(Product product)
    {
        if (string.IsNullOrWhiteSpace(product.Name) || string.IsNullOrWhiteSpace(product.Article)
            || product.Width < 0 || product.PartnerPrice < 0
            || decimal.Round(product.Width, 2) != product.Width || decimal.Round(product.PartnerPrice, 2) != product.PartnerPrice
            || product.Materials.Any(m => m.Quantity <= 0 || decimal.Round(m.Quantity, 4) != m.Quantity))
            throw new ArgumentException("Проверьте поля товара и расход материалов.");
        bool adding = product.Id == 0;
        string sql = adding
            ? "INSERT INTO products(article,type_id,name,partner_price,roll_width) VALUES(@a,@t,@n,@p,@w)"
            : "UPDATE products SET article=@a,type_id=@t,name=@n,partner_price=@p,roll_width=@w WHERE id=@id";
        using var connection = Connection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = Command(sql, connection, transaction);
        command.Parameters.AddWithValue("@a", product.Article);
        command.Parameters.AddWithValue("@t", product.Type.Id);
        command.Parameters.AddWithValue("@n", product.Name);
        command.Parameters.AddWithValue("@p", product.PartnerPrice);
        command.Parameters.AddWithValue("@w", product.Width);
        if (!adding)
            command.Parameters.AddWithValue("@id", product.Id);
        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("Запись не найдена. Вернитесь в каталог и обновите список.");
        long id = product.Id;
        if (adding)
        {
            using var lastId = Command(local ? "SELECT last_insert_rowid()" : "SELECT LAST_INSERT_ID()", connection, transaction);
            id = Convert.ToInt64(lastId.ExecuteScalar());
        }
        // Обновляем только состав выбранного товара в той же транзакции.
        var keep = product.Materials.Select(m => m.Id).ToHashSet();
        using var read = Command("SELECT material_id FROM product_materials WHERE product_id=@id" + (local ? "" : " FOR UPDATE"), connection, transaction);
        read.Parameters.AddWithValue("@id", id);
        var removed = new List<int>();
        using (var rows = read.ExecuteReader())
        {
            while (rows.Read())
                if (!keep.Contains(rows.GetInt32(0)))
                    removed.Add(rows.GetInt32(0));
        }
        foreach (int materialId in removed)
        {
            using var unlink = Command("DELETE FROM product_materials WHERE product_id=@id AND material_id=@m", connection, transaction);
            unlink.Parameters.AddWithValue("@id", id);
            unlink.Parameters.AddWithValue("@m", materialId);
            unlink.ExecuteNonQuery();
        }
        foreach (var material in product.Materials)
        {
            using var insert = Command("INSERT INTO product_materials(product_id,material_id,quantity) VALUES(@p,@m,@q)"
                + (local ? " ON CONFLICT(product_id,material_id) DO UPDATE SET quantity=@q" : " ON DUPLICATE KEY UPDATE quantity=@q"), connection, transaction);
            insert.Parameters.AddWithValue("@p", id);
            insert.Parameters.AddWithValue("@m", material.Id);
            insert.Parameters.AddWithValue("@q", material.Quantity);
            insert.ExecuteNonQuery();
        }
        string imageSql = product.Photo == null
            ? "DELETE FROM wallpaper_images WHERE product_id=@id"
            : "INSERT INTO wallpaper_images VALUES(@id,@photo)"
                + (local ? " ON CONFLICT(product_id) DO UPDATE SET picture=@photo" : " ON DUPLICATE KEY UPDATE picture=@photo");
        using var image = Command(imageSql, connection, transaction);
        image.Parameters.AddWithValue("@id", id);
        if (product.Photo != null)
            image.Parameters.AddWithValue("@photo", product.Photo);
        image.ExecuteNonQuery();
        transaction.Commit();
    }

    public List<Material> Materials()
    {
        using var connection = Connection();
        connection.Open();
        using var command = Command("SELECT id,name,unit,price,type_id,stock,min_stock,pack_size FROM materials ORDER BY id", connection);
        using var rows = command.ExecuteReader();
        var result = new List<Material>();
        while (rows.Read())
            result.Add(new Material(rows.GetInt32(0), rows.GetString(1), rows.GetString(2), 0, rows.GetDecimal(3),
                rows.GetInt32(4), rows.GetDecimal(5), rows.GetDecimal(6), rows.GetDecimal(7)));
        return result;
    }

    public (Dictionary<int, decimal> Factors, List<MaterialType> Types) Rules()
    {
        using var db = Connection();
        db.Open();
        var factors = new Dictionary<int, decimal>();
        using var first = Command("SELECT id,factor FROM product_types", db);
        using (var rows = first.ExecuteReader())
            while (rows.Read())
                factors.Add(rows.GetInt32(0), rows.GetDecimal(1));
        var types = new List<MaterialType>();
        using var second = Command("SELECT id,name,defect FROM material_types ORDER BY name", db);
        using var data = second.ExecuteReader();
        while (data.Read())
            types.Add(new(data.GetInt32(0), data.GetString(1), data.GetDecimal(2)));
        return (factors, types);
    }

    public void SaveRules(int type, decimal factor, string name, decimal defect)
    {
        using var db = Connection();
        db.Open();
        using var tx = db.BeginTransaction();
        using var first = Command(
            "UPDATE product_types SET factor=@f WHERE id=@id", db, tx);
        first.Parameters.AddWithValue("@id", type);
        first.Parameters.AddWithValue("@f", factor);
        first.ExecuteNonQuery();
        using var second = Command(
            "INSERT INTO material_types(name,defect) VALUES(@name,@d)"
                + (local ? " ON CONFLICT(name) DO UPDATE SET defect=@d" : " ON DUPLICATE KEY UPDATE defect=@d"), db, tx);
        second.Parameters.AddWithValue("@name", name);
        second.Parameters.AddWithValue("@d", defect);
        second.ExecuteNonQuery();
        tx.Commit();
    }
}

public record MaterialType(int Id, string Name, decimal Defect)
{
    public override string ToString() => Name;
}


internal static class SqlParameters
{
    internal static void AddWithValue(this DbParameterCollection parameters, string name, object value)
    {
        DbParameter parameter = parameters is SqliteParameterCollection
            ? new SqliteParameter() : new MySqlParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        parameters.Add(parameter);
    }
}
