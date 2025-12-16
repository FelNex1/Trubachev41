using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Trubachev41
{
    public partial class ServicePage : Page
    {
        private List<Product> allProducts;
        private List<Product> currentServices;
        private User currentUser;
        private List<OrderProduct> orderProducts = new List<OrderProduct>();
        private int currentOrderCode = 0;

        public ServicePage(User user)
        {
            InitializeComponent();
            currentUser = user;
            InitializeUserInfo();
            LoadProducts();

            // Генерируем код заказа
            currentOrderCode = GenerateOrderCode();

            ProductListView.MouseRightButtonUp += ProductListView_MouseRightButtonUp;

            // Инициализируем видимость кнопки
            UpdateOrderButtonVisibility();
        }

        private int GenerateOrderCode()
        {
            var context = Trubachev41Entities.GetContext();
            Random rnd = new Random();
            int code;

            do
            {
                code = rnd.Next(100000, 999999);
            }
            while (context.Order.Any(o => o.OrderCode == code));

            return code;
        }

        private void UpdateOrderButtonVisibility()
        {
            if (ViewOrderButton != null)
            {
                ViewOrderButton.Visibility = orderProducts.Count > 0 ?
                    Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void InitializeUserInfo()
        {
            if (currentUser.UserID == 0 || currentUser.UserLogin == "guest")
            {
                FIOTB.Text = "Вы вошли как гость";
                RoleTB.Text = "Гость";
            }
            else
            {
                FIOTB.Text = "Вы авторизованы как " + currentUser.UserSurname + " " +
                           currentUser.UserName + " " + currentUser.UserPatronymic;
                switch (currentUser.UserRole)
                {
                    case 1: RoleTB.Text = "Клиент"; break;
                    case 2: RoleTB.Text = "Менеджер"; break;
                    case 3: RoleTB.Text = "Администратор"; break;
                }
            }
        }

        private void LoadProducts()
        {
            allProducts = Trubachev41Entities.GetContext().Product.ToList();
            currentServices = allProducts.ToList();
            ProductListView.ItemsSource = currentServices;
            ComboType.SelectedIndex = 0;
            UpdateRecordsCount();
        }

        private void ProductListView_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            var item = ItemsControl.ContainerFromElement(ProductListView,
                e.OriginalSource as DependencyObject) as ListViewItem;

            if (item != null)
            {
                var product = item.Content as Product;
                if (product != null)
                {
                    ShowProductContextMenu(product, e.GetPosition(ProductListView));
                }
            }
        }

        private void ShowProductContextMenu(Product product, Point position)
        {
            ContextMenu contextMenu = new ContextMenu();

            MenuItem addToOrderItem = new MenuItem();
            addToOrderItem.Header = "Добавить к заказу";
            addToOrderItem.Click += (s, e) => AddProductToOrder(product);

            contextMenu.Items.Add(addToOrderItem);

            contextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            contextMenu.IsOpen = true;
        }

        private void AddProductToOrder(Product product)
        {
            try
            {
                if (product.ProductQuantityInStock <= 0)
                {
                    MessageBox.Show($"Товар \"{product.ProductName}\" отсутствует на складе!",
                        "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var existingItem = orderProducts.FirstOrDefault(op =>
                    op.ProductArticleNumber == product.ProductArticleNumber);

                if (existingItem != null)
                {
                    if (existingItem.ProductCount + 1 > product.ProductQuantityInStock)
                    {
                        MessageBox.Show($"Недостаточно товара на складе!",
                            "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    existingItem.ProductCount++;
                }
                else
                {
                    var orderProduct = new OrderProduct
                    {
                        ProductArticleNumber = product.ProductArticleNumber,
                        ProductCount = 1,
                        Product = product
                    };
                    orderProducts.Add(orderProduct);
                }

                UpdateOrderButtonVisibility();

                MessageBox.Show($"Товар \"{product.ProductName}\" добавлен в заказ!",
                    "Успешно", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ViewOrderButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (orderProducts.Count == 0)
                {
                    MessageBox.Show("Заказ пуст", "Информация",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // Создаем временный заказ
                var tempOrder = new Order
                {
                    OrderDate = DateTime.Now,
                    OrderStatus = "Новый",
                    OrderCode = currentOrderCode,
                    OrderClientID = currentUser.UserID > 0 ? currentUser.UserID : (int?)null
                };

                // Открываем окно заказа
                var orderWindow = new OrderWindow(tempOrder, orderProducts, currentUser);

                // Подписываемся на событие обновления заказа
                orderWindow.OrderUpdated -= OrderWindow_OrderUpdated;

                orderWindow.Owner = Window.GetWindow(this);
                orderWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OrderWindow_OrderUpdated(object sender, EventArgs e)
        {
            var orderWindow = sender as OrderWindow;
            if (orderWindow != null)
            {
                // Получаем обновленный список товаров
                orderProducts = orderWindow.GetOrderProducts();

                // Если заказ оформлен
                if (orderWindow.IsOrderCompleted)
                {
                    // Сохраняем заказ в БД
                    SaveOrderToDatabase(currentOrderCode);

                    // Создаем новый заказ
                    orderProducts.Clear();
                    currentOrderCode = GenerateOrderCode();

                    MessageBox.Show($"Заказ №{currentOrderCode} успешно оформлен!",
                        "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                }

                UpdateOrderButtonVisibility();
            }
        }

        private void SaveOrderToDatabase(int orderCode)
        {

        }

        private DateTime CalculateDeliveryDate()
        {
            int lowStockItems = orderProducts.Count(op =>
                op.Product != null && op.Product.ProductQuantityInStock < 3);

            return DateTime.Now.AddDays(lowStockItems > 0 ? 6 : 3);
        }

        private void UpdateRecordsCount()
        {
            if (allProducts == null) return;

            int displayedCount = currentServices?.Count ?? 0;
            int totalCount = allProducts.Count;
            RecordsCountText.Text = $"кол-во {displayedCount} из {totalCount}";
        }

        private void UpdateServices()
        {
            currentServices = allProducts.ToList();

            if (ComboType.SelectedIndex == 0)
            {
                currentServices = currentServices.Where(p =>
                    Convert.ToDouble(p.ProductDiscountAmount) >= 0 &&
                    Convert.ToDouble(p.ProductDiscountAmount) <= 100).ToList();
            }
            else if (ComboType.SelectedIndex == 1)
            {
                currentServices = currentServices.Where(p =>
                    Convert.ToDouble(p.ProductDiscountAmount) >= 0 &&
                    Convert.ToDouble(p.ProductDiscountAmount) <= 9.99).ToList();
            }
            else if (ComboType.SelectedIndex == 2)
            {
                currentServices = currentServices.Where(p =>
                    Convert.ToDouble(p.ProductDiscountAmount) >= 10 &&
                    Convert.ToDouble(p.ProductDiscountAmount) <= 14.99).ToList();
            }
            else if (ComboType.SelectedIndex == 3)
            {
                currentServices = currentServices.Where(p =>
                    Convert.ToDouble(p.ProductDiscountAmount) >= 15 &&
                    Convert.ToDouble(p.ProductDiscountAmount) <= 100).ToList();
            }

            currentServices = currentServices.Where(p =>
                p.ProductName.ToLower().Contains(TBoxSearch.Text.ToLower())).ToList();

            if (RButtonDown.IsChecked == true)
            {
                currentServices = currentServices.OrderByDescending(p => p.ProductCost).ToList();
            }
            else if (RButtonUp.IsChecked == true)
            {
                currentServices = currentServices.OrderBy(p => p.ProductCost).ToList();
            }

            ProductListView.ItemsSource = currentServices;
            UpdateRecordsCount();
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            // Этот метод можно удалить, если не используется
        }

        private void TBoxSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateServices();
        }

        private void ComboType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateServices();
        }

        private void RButtonDown_Checked(object sender, RoutedEventArgs e)
        {
            UpdateServices();
        }

        private void RButtonUp_Checked(object sender, RoutedEventArgs e)
        {
            UpdateServices();
        }

        private void TBoxCount_TextChanged(object sender, TextChangedEventArgs e)
        {
            // Этот метод можно удалить, если не используется
        }
    }
}