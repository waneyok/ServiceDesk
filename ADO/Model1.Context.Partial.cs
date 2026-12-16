//------------------------------------------------------------------------------
// Дополнение к сгенерированному ADO-контексту (partial class).
// Основной файл ADO\Model1.Context.cs не изменяется — здесь добавлен только
// дополнительный конструктор, принимающий готовую строку подключения.
// Это позволяет пересоздавать контекст по свежему App.config при нажатии
// кнопки «Обновить», без перекомпиляции и перезапуска приложения.
//------------------------------------------------------------------------------

namespace ServiceDesk.ADO
{
    public partial class ServiceDeskRostelecomEntities
    {
        /// <summary>
        /// Создаёт контекст по явно заданной EntityClient-строке подключения.
        /// </summary>
        public ServiceDeskRostelecomEntities(string entityConnectionString)
            : base(entityConnectionString)
        {
        }
    }
}
