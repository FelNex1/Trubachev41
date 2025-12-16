using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Trubachev41
{
    public partial class OrderWindow : Window
    {
        private List<PickupPoint> PickupPoints;
        private Order CurrentOrder;
        private List<OrderProduct> OrderProducts;
        private User CurrentUser;
        private bool isProcessing = false; // Флаг для защиты от множественного нажатия

        // Публичное событие
        public event EventHandler OrderUpdated;

        // Публичное свойство
        public bool IsOrderCompleted { get; private set; }

        // Конструктор
        public OrderWindow(Order order, List<OrderProduct> orderProducts, User user)
        {
            InitializeComponent();

            this.CurrentOrder = order;
            this.OrderProducts = orderProducts;
            this.CurrentUser = user;
            this.IsOrderCompleted = false;

            LoadOrderInfo();
            LoadPickupPointsData();
            CalculateOrderTotal();
            CalculateDeliveryDateInfo();
            InitializeListViewContextMenu();
        }

        // Метод для получения списка товаров заказа
        public List<OrderProduct> GetOrderProducts()
        {
            return OrderProducts;
        }

        // Метод для вызова события обновления
        protected virtual void OnOrderUpdated()
        {
            // Вызываем событие только если заказ завершен
            if (IsOrderCompleted)
            {
                OrderUpdated?.Invoke(this, EventArgs.Empty);
            }
        }

        // Инициализация контекстного меню для списка товаров
        private void InitializeListViewContextMenu()
        {
            ContextMenu contextMenu = new ContextMenu();

            MenuItem deleteItem = new MenuItem();
            deleteItem.Header = "Удалить из заказа";
            deleteItem.Click += DeleteMenuItem_Click;

            contextMenu.Items.Add(deleteItem);
            OrderItemsListView.ContextMenu = contextMenu;
        }

        // Обработчик удаления товара через контекстное меню
        private void DeleteMenuItem_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (OrderItemsListView.SelectedItem is OrderProduct selectedProduct)
                {
                    var result = MessageBox.Show($"Удалить товар '{selectedProduct.Product?.ProductName}' из заказа?",
                        "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        // Удаляем товар из списка
                        OrderProducts.Remove(selectedProduct);

                        // Обновляем отображение
                        RefreshOrderItemsList();

                        // Пересчитываем сумму и дату доставки
                        CalculateOrderTotal();
                        CalculateDeliveryDateInfo();

                        MessageBox.Show("Товар удален из заказа", "Информация",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка удаления: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Метод для обновления списка товаров
        private void RefreshOrderItemsList()
        {
            OrderItemsListView.ItemsSource = null;
            OrderItemsListView.ItemsSource = OrderProducts;
        }

        // Метод 1: Загрузка информации о заказе
        private void LoadOrderInfo()
        {
            try
            {
                // Дата заказа
                DateTextBlock.Text = DateTime.Now.ToString("dd.MM.yyyy HH:mm");

                // Номер заказа
                OrderNumberTextBlock.Text = $"№{CurrentOrder.OrderCode}";

                // Информация о клиенте
                if (CurrentUser.UserID > 0 && CurrentUser.UserLogin != "guest")
                {
                    ClientTextBlock.Text = $"{CurrentUser.UserSurname} {CurrentUser.UserName} {CurrentUser.UserPatronymic}";
                }
                else
                {
                    ClientTextBlock.Text = "Гость";
                }

                // Загружаем товары в ListView
                RefreshOrderItemsList();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки данных: {ex.Message}");
            }
        }

        // Метод 2: Расчет даты доставки
        private void CalculateDeliveryDateInfo()
        {
            try
            {
                bool hasLowStockItems = false;
                List<string> lowStockProducts = new List<string>();

                // Проверяем каждый товар в заказе
                foreach (var orderProduct in OrderProducts)
                {
                    if (orderProduct.Product != null)
                    {
                        int stockQuantity = orderProduct.Product.ProductQuantityInStock;

                        // ЛОГИКА: Если остаток на складе МЕНЬШЕ 3 (т.е. 2, 1, 0)
                        // Это соответствует условию "менее 3 позиций или отсутствует"
                        if (stockQuantity < 3)
                        {
                            hasLowStockItems = true;
                            lowStockProducts.Add($"{orderProduct.Product.ProductName} (остаток: {stockQuantity} шт.)");
                        }
                    }
                }

                // Определяем срок доставки по условию:
                // - Если ВСЕ товары в количестве 3 или более -> 3 дня
                // - Если ХОТЯ БЫ ОДИН товар менее 3 или отсутствует -> 6 дней
                int deliveryDays = hasLowStockItems ? 6 : 3;
                DateTime deliveryDate = DateTime.Now.AddDays(deliveryDays);

                // Обновляем отображение
                DeliveryDateTextBlock.Text = $"{deliveryDate:dd.MM.yyyy} ({deliveryDays} дней)";
                CurrentOrder.OrderDeliveryDate = deliveryDate;

                // Добавляем подсказку с информацией о товарах с низким остатком
                if (hasLowStockItems && lowStockProducts.Any())
                {
                    string tooltipText = $"Срок доставки увеличен до 6 дней из-за:\n";
                    tooltipText += string.Join("\n", lowStockProducts);
                    DeliveryDateTextBlock.ToolTip = tooltipText;
                }
                else if (!hasLowStockItems && OrderProducts.Any())
                {
                    DeliveryDateTextBlock.ToolTip = "Все товары в наличии (3+ шт.)\nСтандартный срок доставки: 3 дня";
                }

                // Для отладки (можно удалить в финальной версии)
                Console.WriteLine($"Рассчитан срок доставки: {deliveryDays} дней. " +
                                 $"Товаров с низким остатком: {lowStockProducts.Count}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка расчета даты доставки: {ex.Message}");
            }
        }

        // Метод 3: Загрузка пунктов выдачи
        private void LoadPickupPointsData()
        {
            try
            {
                using (var context = new Trubachev41Entities())
                {
                    PickupPoints = context.PickupPoint.ToList();

                    if (PickupPoints == null || !PickupPoints.Any())
                    {
                        // Создаем тестовые данные
                        CreateTestPickupPoints(context);
                        PickupPoints = context.PickupPoint.ToList();
                    }

                    // Создаем список для отображения с полным адресом
                    var displayList = new List<dynamic>();

                    foreach (var point in PickupPoints)
                    {
                        displayList.Add(new
                        {
                            Id = point.PickupPointID,
                            DisplayText = $"{point.PickupPoint1}, {point.PickupPointCity}, {point.PickupPointStreet}",
                            Point = point
                        });
                    }

                    // Настраиваем ComboBox
                    ComboType.ItemsSource = displayList;
                    ComboType.DisplayMemberPath = "DisplayText";
                    ComboType.SelectedValuePath = "Id";

                    if (displayList.Any())
                    {
                        ComboType.SelectedIndex = 0;
                        CurrentOrder.OrderPickupPoint = PickupPoints[0].PickupPointID;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки пунктов выдачи: {ex.Message}");
            }
        }

        // Создание тестовых данных
        private void CreateTestPickupPoints(Trubachev41Entities context)
        {
            try
            {
                if (!context.PickupPoint.Any())
                {
                    var points = new List<PickupPoint>
                    {
                        new PickupPoint
                        {
                            PickupPoint1 = "Центральный офис",
                            PickupPointCity = "Москва",
                            PickupPointStreet = "ул. Тверская, д. 1",
                            OrderPickupPoint = 1
                        },
                        new PickupPoint
                        {
                            PickupPoint1 = "Торговый центр 'Метро'",
                            PickupPointCity = "Москва",
                            PickupPointStreet = "пр. Вернадского, д. 88",
                            OrderPickupPoint = 2
                        }
                    };

                    context.PickupPoint.AddRange(points);
                    context.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                // Игнорируем ошибку создания тестовых данных
            }
        }
        
        // Метод 4: Расчет итоговой суммы
        private void CalculateOrderTotal()
        {
            try
            {
                decimal totalCost = 0;
                decimal totalDiscount = 0;
                int totalItems = 0;

                foreach (var item in OrderProducts)
                {
                    if (item.Product != null)
                    {
                        decimal itemCost = item.Product.ProductCost * item.ProductCount;
                        decimal itemDiscount = itemCost * item.Product.ProductDiscountAmount / 100m;

                        totalCost += itemCost;
                        totalDiscount += itemDiscount;
                        totalItems += item.ProductCount;
                    }
                }

                decimal finalCost = totalCost - totalDiscount;

                // Обновляем отображение
                TotalTextBlock.Text = $"Общая сумма: {totalCost:C}";
                DiscountTextBlock.Text = $"Скидка: {totalDiscount:C}";
                FinalTextBlock.Text = $"Итого к оплате: {finalCost:C} ({totalItems} шт.)";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка расчета суммы: {ex.Message}");
            }
        }

        // Метод 5: Обработчик выбора пункта выдачи
        private void ComboType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (ComboType.SelectedValue != null)
                {
                    CurrentOrder.OrderPickupPoint = (int)ComboType.SelectedValue;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка выбора пункта: {ex.Message}");
            }
        }

        // Метод 6: Сохранение заказа в базу данных
        private bool SaveOrderToDatabase()
        {
            try
            {
                using (var context = new Trubachev41Entities())
                {
                    // Устанавливаем статус заказа
                    CurrentOrder.OrderStatus = "Новый";

                    // Пересчитываем дату доставки перед сохранением
                    CalculateDeliveryDateInfo();

                    // Добавляем заказ
                    context.Order.Add(CurrentOrder);

                    // Добавляем товары заказа
                    foreach (var orderProduct in OrderProducts)
                    {
                        var newOrderProduct = new OrderProduct
                        {
                            OrderID = CurrentOrder.OrderID,
                            ProductArticleNumber = orderProduct.ProductArticleNumber,
                            ProductCount = orderProduct.ProductCount
                        };
                        context.OrderProduct.Add(newOrderProduct);

                        // Обновляем количество товара на складе
                        var product = context.Product.Find(orderProduct.ProductArticleNumber);
                        if (product != null)
                        {
                            product.ProductQuantityInStock -= orderProduct.ProductCount;
                            if (product.ProductQuantityInStock < 0)
                                product.ProductQuantityInStock = 0;
                        }
                    }

                    // Сохраняем изменения
                    context.SaveChanges();

                    MessageBox.Show($"Заказ №{CurrentOrder.OrderCode} успешно оформлен!\n" +
                                  $"Товаров: {OrderProducts.Sum(op => op.ProductCount)} шт.\n" +
                                  $"Дата доставки: {CurrentOrder.OrderDeliveryDate:dd.MM.yyyy}\n" +
                                  $"Сумма: {FinalTextBlock.Text}",
                        "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                    return true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сохранения: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        // Метод 7: Кнопка сохранения заказа
        private void SaveBtn_Click(object sender, RoutedEventArgs e)
        {
            // Защита от множественного нажатия
            if (isProcessing)
            {
                return;
            }

            try
            {
                isProcessing = true;

                // Проверка наличия товаров
                if (OrderProducts.Count == 0)
                {
                    MessageBox.Show("Заказ пуст! Добавьте товары.", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Проверка выбора пункта выдачи
                if (ComboType.SelectedItem == null)
                {
                    MessageBox.Show("Выберите пункт выдачи!", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Проверяем наличие всех товаров перед сохранением
                foreach (var orderProduct in OrderProducts)
                {
                    if (orderProduct.Product != null && orderProduct.ProductCount > orderProduct.Product.ProductQuantityInStock)
                    {
                        MessageBox.Show($"Товара '{orderProduct.Product.ProductName}' недостаточно на складе!\n" +
                                      $"Требуется: {orderProduct.ProductCount} шт., В наличии: {orderProduct.Product.ProductQuantityInStock} шт.",
                            "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                }

                // Подтверждение
                var result = MessageBox.Show("Оформить заказ?\n\n" +
                                           $"Дата доставки: {DeliveryDateTextBlock.Text}\n" +
                                           $"Итоговая сумма: {FinalTextBlock.Text}",
                    "Подтверждение заказа", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    // Сохраняем заказ в базу данных
                    bool isSaved = SaveOrderToDatabase();

                    if (isSaved)
                    {
                        // Устанавливаем флаг завершения заказа
                        this.IsOrderCompleted = true;

                        // Вызываем событие обновления
                        OnOrderUpdated();

                        this.DialogResult = true;
                        this.Close();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка оформления заказа: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                isProcessing = false;
            }
        }

        // Метод 8: Обработчик двойного клика для удаления товара
        private void OrderItemsListView_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            DeleteMenuItem_Click(sender, e);
        }

        // Метод 9: Отмена заказа
        private void CancelBtn_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show("Отменить заказ?\nВсе внесенные изменения будут потеряны.",
                    "Подтверждение отмены", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    // Устанавливаем флаг, что заказ не завершен
                    this.IsOrderCompleted = false;

                    // Вызываем событие обновления (чтобы обновить корзину в ServicePage)
                    OnOrderUpdated();

                    this.DialogResult = false;
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}");
            }
        }

        // Обработчик для кнопки увеличения количества товара (+)
        private void AddProduct_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Получаем кнопку, которая была нажата
                Button button = sender as Button;
                if (button == null) return;

                // Получаем OrderProduct из DataContext кнопки
                OrderProduct orderProduct = button.DataContext as OrderProduct;
                if (orderProduct == null || orderProduct.Product == null) return;

                // Проверяем доступное количество на складе
                if (orderProduct.ProductCount + 1 > orderProduct.Product.ProductQuantityInStock)
                {
                    MessageBox.Show($"Недостаточно товара на складе!\n" +
                                  $"Товар: {orderProduct.Product.ProductName}\n" +
                                  $"Максимально доступно: {orderProduct.Product.ProductQuantityInStock} шт.",
                        "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Увеличиваем количество
                orderProduct.ProductCount++;

                // Обновляем отображение
                RefreshOrderItemsList();
                CalculateOrderTotal();
                CalculateDeliveryDateInfo();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при увеличении количества: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Обработчик для кнопки уменьшения количества товара (-)
        private void RemoveProduct_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Получаем кнопку, которая была нажата
                Button button = sender as Button;
                if (button == null) return;

                // Получаем OrderProduct из DataContext кнопки
                OrderProduct orderProduct = button.DataContext as OrderProduct;
                if (orderProduct == null || orderProduct.Product == null) return;

                // Проверяем, что количество больше 1
                if (orderProduct.ProductCount <= 1)
                {
                    // Если количество равно 1, предлагаем удалить товар полностью
                    var result = MessageBox.Show($"Количество товара '{orderProduct.Product.ProductName}' равно 1.\n" +
                                               "Удалить товар из заказа?",
                        "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        // Удаляем товар из списка
                        OrderProducts.Remove(orderProduct);

                        // Обновляем отображение
                        RefreshOrderItemsList();
                        CalculateOrderTotal();
                        CalculateDeliveryDateInfo();

                        MessageBox.Show($"Товар '{orderProduct.Product.ProductName}' удален из заказа",
                            "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                else
                {
                    // Уменьшаем количество (больше 1)
                    orderProduct.ProductCount--;

                    // Обновляем отображение
                    RefreshOrderItemsList();
                    CalculateOrderTotal();
                    CalculateDeliveryDateInfo();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при уменьшении количества: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}