PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS employees (
    id INTEGER PRIMARY KEY,
    username TEXT NOT NULL UNIQUE CHECK(length(username) BETWEEN 1 AND 100),
    full_name TEXT NOT NULL,
    password_hash TEXT NOT NULL,
    password_new TEXT NOT NULL DEFAULT '',
    role TEXT NOT NULL CHECK(role IN ('admin','manager')),
    is_active INTEGER NOT NULL DEFAULT 1 CHECK(is_active IN (0,1))
);
CREATE TABLE IF NOT EXISTS clients (
    id INTEGER PRIMARY KEY,
    last_name TEXT NOT NULL CHECK(length(last_name) BETWEEN 1 AND 100),
    first_name TEXT NOT NULL CHECK(length(first_name) BETWEEN 1 AND 100),
    patronymic TEXT NOT NULL DEFAULT '' CHECK(length(patronymic) <= 100),
    phone TEXT NOT NULL CHECK(length(phone) BETWEEN 8 AND 16),
    email TEXT NOT NULL DEFAULT '' CHECK(length(email) <= 254),
    comments TEXT NOT NULL DEFAULT '' CHECK(length(comments) <= 2000),
    search_name TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS clients_phone_idx ON clients(phone);
CREATE INDEX IF NOT EXISTS clients_name_idx ON clients(search_name);
INSERT INTO employees(username,full_name,role,password_hash) VALUES('admin','Ирина Лебедева','admin','AQAAAAIAAYagAAAAEMw/yRcuOD5sD6+v0ceaom0KBkzsaKW0Hf6PSdu2S0MXZjOTyx0DCbg89O01h4yJuA==');
INSERT INTO employees(username,full_name,role,password_hash) VALUES('manager','Анна Морозова','manager','AQAAAAIAAYagAAAAEGMkb4km3EzMBcVQikHjkf2OnKWd2DUMBSxWb2CEscE7yRVTgquSQYkc90ey07VgDg==');
INSERT INTO clients(last_name,first_name,phone,search_name) VALUES('Иванова','Мария','79000000000','ИВАНОВА МАРИЯ');
INSERT INTO clients(last_name,first_name,phone,search_name) VALUES('Соколов','Андрей','79000000001','СОКОЛОВ АНДРЕЙ');
INSERT INTO clients(last_name,first_name,phone,search_name) VALUES('Петрова','Ольга','79000000002','ПЕТРОВА ОЛЬГА');
