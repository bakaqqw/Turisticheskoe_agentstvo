CREATE TABLE countries(id INTEGER PRIMARY KEY,name TEXT UNIQUE NOT NULL);
CREATE TABLE destinations(id INTEGER PRIMARY KEY,country_id INTEGER NOT NULL REFERENCES countries,city_name TEXT NOT NULL,UNIQUE(country_id,city_name));
CREATE TABLE hotels(id INTEGER PRIMARY KEY,destination_id INTEGER NOT NULL REFERENCES destinations,name TEXT NOT NULL,UNIQUE(destination_id,name));
CREATE TABLE tour_operators(id INTEGER PRIMARY KEY,name TEXT UNIQUE NOT NULL);
CREATE TABLE tours(id INTEGER PRIMARY KEY,title TEXT NOT NULL,hotel_id INTEGER NOT NULL REFERENCES hotels,operator_id INTEGER NOT NULL REFERENCES tour_operators,starts_on TEXT NOT NULL,ends_on TEXT NOT NULL CHECK(ends_on>=starts_on),services TEXT NOT NULL,price_kopecks INTEGER NOT NULL CHECK(price_kopecks>0),is_active INTEGER NOT NULL);
CREATE TABLE bookings(id INTEGER PRIMARY KEY,client_id INTEGER NOT NULL REFERENCES clients,tour_id INTEGER NOT NULL REFERENCES tours,manager_id INTEGER NOT NULL REFERENCES employees,travelers_count INTEGER NOT NULL CHECK(travelers_count>0),total_price_kopecks INTEGER NOT NULL,status TEXT NOT NULL,created_at TEXT DEFAULT CURRENT_TIMESTAMP,cancel_reason TEXT DEFAULT '');
CREATE INDEX bookings_client ON bookings(client_id);
CREATE TABLE payments(id INTEGER PRIMARY KEY,booking_id INTEGER NOT NULL REFERENCES bookings,amount INTEGER NOT NULL CHECK(amount>0),paid_on TEXT NOT NULL,method TEXT NOT NULL,employee_id INTEGER NOT NULL REFERENCES employees,token TEXT UNIQUE NOT NULL);
CREATE TABLE refunds(booking_id INTEGER PRIMARY KEY REFERENCES bookings, amount INTEGER NOT NULL CHECK(amount>0), employee_id INTEGER NOT NULL REFERENCES employees, refunded_on TEXT DEFAULT CURRENT_DATE);
CREATE INDEX payments_booking ON payments(booking_id);
INSERT INTO countries VALUES(1,'Россия'),(2,'Турция');
INSERT INTO destinations VALUES(1,1,'Сочи'),(2,2,'Анталья');
INSERT INTO hotels VALUES(1,1,'Приморский'),(2,2,'Лагуна');
INSERT INTO tour_operators VALUES(1,'Восток'),(2,'Меридиан');
INSERT INTO tours VALUES(1,'Неделя в Сочи',1,1,date('now','+30 days'),date('now','+37 days'),'Проживание, завтраки, трансфер',4200000,1),
(2,'Отдых в Анталье',2,2,date('now','+60 days'),date('now','+67 days'),'Перелёт, проживание, полный пансион',7800000,1);
