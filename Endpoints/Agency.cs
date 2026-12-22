using TravelAgency.Data;
using TravelAgency.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using System.Security.Claims;
using System.Globalization;
using static TravelAgency.Data.AgencyDatabase;

namespace TravelAgency.Endpoints;

public static class Agency
{
    static List<Dictionary<string,object>> Rows(SqliteConnection db,string sql) =>
        Read(db,sql,r => Enumerable.Range(0,r.FieldCount).ToDictionary(r.GetName,r.GetValue));

    public static void MapAgency(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapGet("/state",(AgencyDatabase database,HttpContext context) => {
            using var db = database.Open();
            bool admin = context.User.IsInRole("admin");
            return Results.Ok(new {
                employees = admin ? Rows(db,"SELECT id,username,full_name,role,is_active FROM employees") : null,
                countries = Rows(db,"SELECT * FROM countries"),
                destinations = Rows(db,"SELECT * FROM destinations"),
                hotels = Rows(db,"SELECT * FROM hotels"),
                operators = Rows(db,"SELECT * FROM tour_operators"),
                tours = Rows(db,"SELECT *,is_active AND starts_on>=date('now','localtime') AS available FROM tours"),
                bookings = Rows(db,"""
                    SELECT b.*,e.full_name,COALESCE((SELECT SUM(amount) FROM payments WHERE booking_id=b.id),0) AS paid
                    FROM bookings b JOIN employees e ON e.id=b.manager_id ORDER BY b.id DESC
                    """),
                refunds = Rows(db,"SELECT * FROM refunds"),
                payments = Rows(db,"SELECT id,booking_id,amount,paid_on,method FROM payments ORDER BY id DESC")
            });
        });
        api.MapGet("/backup",(AgencyDatabase database) => {
            using var db=database.Open();
            string path=Path.GetTempFileName();
            try {
                using (var copy=new SqliteConnection($"Data Source={path};Pooling=False")) {
                    copy.Open();
                    db.BackupDatabase(copy);
                }
                return Results.File(File.ReadAllBytes(path),"application/octet-stream",$"agency-{DateTime.Now:yyyyMMdd-HHmmss}.sqlite3");
            } finally { File.Delete(path); }
        }).RequireAuthorization(policy=>policy.RequireRole("admin"));
        api.MapPost("/save/{kind}",Save);
    }

    static IResult Save(string kind, Dictionary<string,string> data, AgencyDatabase database,HttpContext context)
    {
        if (kind is not ("clients" or "bookings" or "payments") && !context.User.IsInRole("admin"))
            return Results.Forbid();
        long user=long.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        string Field(string key) => data.GetValueOrDefault(key,"").Trim();
        string Required(string key) => Field(key).Length is >0 and <= 500 ? Field(key)
            : throw new ArgumentException("Заполните обязательные поля. Максимальная длина — 500 символов.");
        long Number(string key) => long.TryParse(Field(key),out var n) && n>0 ? n : throw new ArgumentException("Укажите положительное целое число.");
        string Date(string key) => DateOnly.TryParseExact(Field(key),"yyyy-MM-dd",out _) ? Field(key) : throw new ArgumentException("Проверьте дату.");
        long Money(string key) {
            if (!decimal.TryParse(Field(key).Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount)
                || amount<=0 || amount>100000000 || amount*100!=decimal.Truncate(amount*100))
                throw new ArgumentException("Введите сумму от 0,01 до 100 000 000 рублей с точностью до копейки.");
            return (long)(amount*100);
        }
        try {
            long id=Field("id")=="" ? 0 : Number("id");
            using var db=database.Open();
            using var tx=db.BeginTransaction();
            void Write(string table,params (string Name,object Value)[] fields) {
                var names=fields.Select(f=>f.Name);
                var sql=id==0 ? $"INSERT INTO {table} ({string.Join(",",names)}) VALUES ({string.Join(",",names.Select(n=>"$"+n))})"
                    : $"UPDATE {table} SET {string.Join(",",names.Select(n=>n+"=$"+n))} WHERE id=$id";
                using var cmd=Command(db,sql,tx);
                foreach(var field in fields) cmd.Parameters.AddWithValue("$"+field.Name,field.Value);
                if(id!=0) cmd.Parameters.AddWithValue("$id",id);
                if(cmd.ExecuteNonQuery()!=1) throw new ArgumentException("Запись не найдена. Обновите страницу.");
            }
            int active=Field("is_active")=="1"?1:0;
            switch(kind) {
                case "clients":
                    var phone=new string(Required("phone").Where(char.IsAsciiDigit).ToArray());
                    if(phone.Length is <8 or >15 || Field("phone").Any(c=>!char.IsAsciiDigit(c)&&!"+()- ".Contains(c)))
                        throw new ArgumentException("Введите телефон из 8–15 цифр.");
                    if(phone.Length==11 && phone[0]=='8') phone="7"+phone[1..];
                    var name=Required("last_name")+" "+Required("first_name")+" "+Field("patronymic");
                    Write("clients",("last_name",Field("last_name")),("first_name",Field("first_name")),("patronymic",Field("patronymic")),
                        ("email",Field("email")),("comments",Field("comments")),("phone",phone),("search_name",name.ToUpperInvariant()));
                    break;
                case "countries": case "operators":
                    Write(kind=="operators"?"tour_operators":"countries",("name",Required("name"))); break;
                case "destinations":
                    Write("destinations",("city_name",Required("city_name")),("country_id",Number("country_id"))); break;
                case "hotels":
                    Write("hotels",("name",Required("name")),("destination_id",Number("destination_id"))); break;
                case "employees":
                    if(id==user) throw new ArgumentException("Свою учётную запись необходимо менять из другой записи администратора.");
                    var fields=new List<(string,object)>{("username",Required("username")),("full_name",Required("full_name")),("role",Required("role")),("is_active",active)};
                    var password=data.GetValueOrDefault("password","");
                    if(id==0 || password!="") {
                        if(password.Length is <8 or >128 || string.IsNullOrWhiteSpace(password)) throw new ArgumentException("Введите пароль длиной 8–128 символов.");
                        fields.Add(("password_hash",new PasswordHasher<string>().HashPassword(Field("username"),password)));
                        fields.Add(("password_new",""));
                    }
                    Write("employees",fields.ToArray()); break;
                case "tours":
                    if(string.CompareOrdinal(Date("ends_on"),Date("starts_on"))<0) throw new ArgumentException("Дата окончания должна быть не раньше начала.");
                    Write("tours",("title",Required("title")),("hotel_id",Number("hotel_id")),("operator_id",Number("operator_id")),
                        ("services",Required("services")),("starts_on",Date("starts_on")),("ends_on",Date("ends_on")),("price_kopecks",Money("price")),("is_active",active)); break;
                case "bookings":
                    SaveBooking(db,tx,id,user,Number("client_id"),Number("tour_id"),Number("travelers_count"),Required("status"),Field("cancel_reason"),Field("refund")=="1"); break;
                case "payments":
                    var booking=Number("booking_id");
                    var amount=Money("amount");
                    var method=Required("method");
                    if(id!=0 || method is not ("Карта" or "Наличные" or "Перевод") || string.CompareOrdinal(Date("paid_on"),DateTime.Today.ToString("yyyy-MM-dd"))>0)
                        throw new ArgumentException("Проверьте способ оплаты и дату. Будущая дата недопустима.");
                    long debt=Scalar(db,"""
                        SELECT total_price_kopecks-COALESCE((SELECT SUM(amount) FROM payments WHERE booking_id=$id),0)
                        FROM bookings WHERE id=$id AND status NOT IN ('Отменена','Завершена')
                        """,tx,("$id",booking));
                    if(amount>debt) throw new ArgumentException("Сумма превышает остаток по заявке.");
                    Write("payments",("booking_id",booking),("amount",amount),("paid_on",Date("paid_on")),("method",method),("employee_id",user),("token",Required("token"))); break;
                default: return Results.NotFound();
            }
            tx.Commit();
            return Results.NoContent();
        } catch(ArgumentException e) {return Results.BadRequest(new {message=e.Message});}
        catch(SqliteException e) when(e.SqliteErrorCode==19) {
            return Results.BadRequest(new {message="Проверьте длину полей, уникальность записи и выбранные значения."});
        }
    }

    static void SaveBooking(SqliteConnection db,SqliteTransaction tx,long id,long user,long client,long tour,long count,string status,string reason,bool refund)
    {
        if(count>100 || status is not ("Новая" or "В работе" or "Ожидает оплаты" or "Завершена" or "Отменена"))
            throw new ArgumentException("Проверьте статус и число туристов (от 1 до 100).");
        long price=Scalar(db,"SELECT price_kopecks FROM tours WHERE id=$t AND is_active=1 AND starts_on>=date('now','localtime')",tx,("$t",tour));
        long paid=Scalar(db,"SELECT COALESCE(SUM(amount),0) FROM payments WHERE booking_id=$id",tx,("$id",id));
        if(id!=0) {
            using var cmd=Command(db,"SELECT client_id,tour_id,travelers_count,total_price_kopecks,status FROM bookings WHERE id=$id",tx,("$id",id));
            using var r=cmd.ExecuteReader();
            if(!r.Read() || r.GetString(4) is "Завершена" or "Отменена") throw new ArgumentException("Заявка закрыта.");
            if(paid>0 && (client!=r.GetInt64(0)||tour!=r.GetInt64(1)||count!=r.GetInt64(2)))
                throw new ArgumentException("После оплаты можно изменить только статус.");
            if(r.GetInt64(1)==tour) price=r.GetInt64(3)/r.GetInt64(2);
        }
        if(price==0) throw new ArgumentException("Выберите доступный тур.");
        long total=price*count;
        if(status=="Завершена" && paid!=total) throw new ArgumentException("Для завершения нужна полная оплата.");
        if(status=="Отменена" && reason=="") throw new ArgumentException("Укажите причину отмены.");
        if(status=="Отменена" && paid>0) {
            if(!refund) throw new ArgumentException("Подтвердите фактический возврат оплаты клиенту.");
            Execute(db,"INSERT INTO refunds(booking_id,amount,employee_id) VALUES($id,$paid,$user)",tx,
                ("$id",id),("$paid",paid),("$user",user));
        }
        string sql=id==0 ? """
            INSERT INTO bookings(client_id,tour_id,manager_id,travelers_count,total_price_kopecks,status,cancel_reason)
            VALUES($c,$t,$u,$n,$total,$s,$reason)
            """ : """
            UPDATE bookings SET client_id=$c,tour_id=$t,travelers_count=$n,total_price_kopecks=$total,status=$s,cancel_reason=$reason WHERE id=$id
            """;
        Execute(db,sql,tx,("$c",client),("$t",tour),("$u",user),("$n",count),("$total",total),("$s",status),("$reason",status=="Отменена"?reason:""),("$id",id));
    }
}
