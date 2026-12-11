"""Пересоздать эталонные файлы по пяти таблицам: python import_data.py <папка с XLSX>"""
from pathlib import Path
from decimal import Decimal, ROUND_HALF_UP
import sys
import sqlite3
import openpyxl

root = Path(sys.argv[1])
folder = Path(__file__).parent

def read(name, size):
    sheet = openpyxl.load_workbook(root / (name + '_import.xlsx'), data_only=True).active
    rows = [tuple(' '.join(v.split()) if isinstance(v, str) else v for v in row)
            for row in list(sheet.values)[1:] if any(v is not None for v in row)]
    if len(rows) != size or any(None in row for row in rows):
        raise ValueError(f'Проверьте строки {name}')
    return rows

pt = read('Product_type', 4)
mt = read('Material_type', 4)
products = read('Products', 20)
materials = read('Materials', 20)
links = read('Product_materials', 80)

def index(rows, col=0):
    keys = {r[col]: i for i, r in enumerate(rows, 1)}
    if len(keys) != len(rows):
        raise ValueError('Неоднозначное имя в справочнике')
    return keys

types, kinds = index(pt), index(mt)
pids, mids = index(products, 1), index(materials)
schema = """
CREATE TABLE product_types (
 id INT AUTO_INCREMENT PRIMARY KEY,
 name VARCHAR(100) NOT NULL UNIQUE,
 factor DECIMAL(20,10) NOT NULL CHECK (factor > 0)
);
CREATE TABLE material_types (
 id INT AUTO_INCREMENT PRIMARY KEY,
 name VARCHAR(100) NOT NULL UNIQUE,
 defect DECIMAL(14,10) NOT NULL CHECK (defect BETWEEN 0 AND 100)
);
CREATE TABLE products (
 id INT AUTO_INCREMENT PRIMARY KEY,
 article VARCHAR(40) NOT NULL,
 type_id INT NOT NULL,
 name VARCHAR(150) NOT NULL,
 partner_price DECIMAL(12,2) NOT NULL CHECK (partner_price >= 0),
 roll_width DECIMAL(8,2) NOT NULL CHECK (roll_width >= 0),
 FOREIGN KEY (type_id) REFERENCES product_types(id)
);
CREATE TABLE materials (
 id INT AUTO_INCREMENT PRIMARY KEY,
 name VARCHAR(150) NOT NULL UNIQUE,
 type_id INT NOT NULL,
 price DECIMAL(12,2) NOT NULL CHECK (price >= 0),
 stock DECIMAL(14,4) NOT NULL CHECK (stock >= 0),
 min_stock DECIMAL(14,4) NOT NULL CHECK (min_stock >= 0),
 pack_size DECIMAL(14,4) NOT NULL CHECK (pack_size > 0),
 unit VARCHAR(12) NOT NULL,
 FOREIGN KEY (type_id) REFERENCES material_types(id)
);
CREATE TABLE product_materials (
 product_id INT NOT NULL,
 material_id INT NOT NULL,
 quantity DECIMAL(12,4) NOT NULL CHECK (quantity > 0),
 PRIMARY KEY(product_id,material_id),
 FOREIGN KEY(product_id) REFERENCES products(id) ON DELETE CASCADE,
 FOREIGN KEY(material_id) REFERENCES materials(id)
);
CREATE TABLE wallpaper_images (
 product_id INT PRIMARY KEY,
 picture MEDIUMBLOB NOT NULL,
 FOREIGN KEY(product_id) REFERENCES products(id) ON DELETE CASCADE
);
"""
def literal(v):
    return "'" + v.replace("'", "''") + "'" if isinstance(v, str) else str(v)

def insert(table, rows):
    return 'INSERT INTO ' + table + ' VALUES\n' + ',\n'.join(
        '(' + ','.join(map(literal, row)) + ')' for row in rows) + ';\n'

data = insert('product_types', [(types[n], n, f) for n, f in pt])
# Excel хранит доли, метод расчёта принимает процентные пункты.
data += insert('material_types', [(kinds[n], n, Decimal(str(d))*100) for n, d in mt])
data += insert('products', [(pids[n], str(a), types[t], n, cost, w) for t,n,a,cost,w in products])
data += insert('materials', [(mids[n], n, kinds[t], *rest) for n,t,*rest in materials])
data += insert('product_materials', [(pids[p], mids[m], q) for p,m,q in links])
db = sqlite3.connect(':memory:')
db.executescript('PRAGMA foreign_keys=ON;\n' + schema.replace('INT AUTO_INCREMENT PRIMARY KEY', 'INTEGER PRIMARY KEY AUTOINCREMENT').replace('INT PRIMARY KEY','INTEGER PRIMARY KEY').replace('MEDIUMBLOB','BLOB') + data)
assert not db.execute('pragma foreign_key_check').fetchall()
assert db.execute('pragma integrity_check').fetchone()[0] == 'ok'
for name, pid in pids.items():
    cost = sum(Decimal(str(q)) * Decimal(str(materials[mids[m]-1][2]))
               for product, m, q in links if product == name)
    print(pid, name, cost.quantize(Decimal("0.01"), rounding=ROUND_HALF_UP))
(folder/'catalog.db').write_bytes(db.serialize())
sql = 'CREATE DATABASE IF NOT EXISTS nash_decor CHARACTER SET utf8mb4;\nUSE nash_decor;\nSET NAMES utf8mb4;\n' + schema.replace('\n);','\n) ENGINE=InnoDB;') + 'START TRANSACTION;\n' + data + 'COMMIT;\n'
(folder/'setup.sql').write_text(sql, encoding='utf-8')

