// Utility functions cho frontend improvements

// Fallback cho SweetAlert2: nếu CDN hoặc file local bị chặn, tạo đối tượng Swal đơn giản để tránh lỗi "Swal is not defined"
if (typeof window !== 'undefined' && typeof window.Swal === 'undefined') {
    console.warn('⚠ SweetAlert2 không load được, đang dùng fallback Swal (alert).');
    window.Swal = {
        fire: function (optionsOrTitle, maybeText, maybeIcon) {
            try {
                // Hỗ trợ cả hai kiểu gọi: Swal.fire('Tiêu đề', 'Nội dung', 'icon') và Swal.fire({ title, text, icon })
                if (typeof optionsOrTitle === 'string') {
                    const title = optionsOrTitle || 'Thông báo';
                    const text = maybeText || '';
                    alert((title ? title + '\n' : '') + text);
                } else if (optionsOrTitle && typeof optionsOrTitle === 'object') {
                    const title = optionsOrTitle.title || 'Thông báo';
                    const text = optionsOrTitle.text || '';
                    alert((title ? title + '\n' : '') + text);
                } else {
                    alert('Thông báo');
                }
            } catch (e) {
                // Nếu alert cũng lỗi thì im lặng, tránh vỡ luồng
                console.error('Fallback Swal.fire error:', e);
            }

            // Trả về một thenable để các đoạn code gọi Swal.fire(...).then(...) không bị lỗi
            return {
                then: function (callback) {
                    if (typeof callback === 'function') {
                        try {
                            // Giả lập kết quả isConfirmed = true để không phá vỡ luồng xử lý
                            callback({ isConfirmed: true });
                        } catch (e) {
                            console.error('Fallback Swal.then error:', e);
                        }
                    }
                }
            };
        }
    };
}

// Global AJAX Error Handler (phụ thuộc vào jQuery)
if (typeof $ !== 'undefined') {
    $(document).ready(function () {
        $.ajaxSetup({
            error: function (xhr, status, error) {
                let message = 'Đã xảy ra lỗi. Vui lòng thử lại.';

                if (xhr.status === 0) {
                    message = 'Không thể kết nối đến server. Vui lòng kiểm tra kết nối mạng.';
                } else if (xhr.status === 404) {
                    message = 'Không tìm thấy tài nguyên.';
                } else if (xhr.status === 401) {
                    message = 'Bạn cần đăng nhập để thực hiện thao tác này.';
                } else if (xhr.status === 403) {
                    message = 'Bạn không có quyền thực hiện thao tác này.';
                } else if (xhr.status >= 500) {
                    message = 'Lỗi server. Vui lòng thử lại sau.';
                }

                // Sử dụng SweetAlert2 đã có sẵn
                if (typeof Swal !== 'undefined') {
                    Swal.fire({
                        icon: 'error',
                        title: 'Lỗi',
                        text: message,
                        confirmButtonColor: '#ce010b'
                    });
                } else {
                    alert(message);
                }
            }
        });
    });
}

// Helper functions sử dụng SweetAlert2
// Các hàm này CHỈ thay đổi giao diện thông báo, không thay đổi luồng xử lý logic
function showSuccess(message, title = 'Thành công!') {
    if (typeof Swal !== 'undefined' && Swal.fire) {
        // Toast nhỏ ở góc trên bên phải cho các thông báo thành công (ví dụ: thêm giỏ hàng)
        Swal.fire({
            icon: 'success',
            title: title,
            text: message,
            toast: true,
            position: 'top-end',
            showConfirmButton: false,
            timer: 2000,
            timerProgressBar: true,
            showCloseButton: true,
            didOpen: (toast) => {
                // Dừng/tiếp tục timer khi hover để người dùng kịp đọc
                toast.addEventListener('mouseenter', Swal.stopTimer);
                toast.addEventListener('mouseleave', Swal.resumeTimer);
            }
        });
    } else {
        // Fallback: dùng alert mặc định nếu Swal không khả dụng
        alert(message);
    }
}

function showError(message, title = 'Lỗi!') {
    if (typeof Swal !== 'undefined' && Swal.fire) {
        // Popup lỗi ở giữa màn hình, yêu cầu người dùng bấm OK
        Swal.fire({
            icon: 'error',
            title: title,
            text: message,
            confirmButtonText: 'Đồng ý',
            confirmButtonColor: '#ce010b',
            allowOutsideClick: false,
            allowEscapeKey: true
        });
    } else {
        alert(message);
    }
}

function showInfo(message, title = 'Thông báo') {
    if (typeof Swal !== 'undefined' && Swal.fire) {
        // Thông báo thông tin chung, kiểu toast nhưng hiển thị lâu hơn một chút
        Swal.fire({
            icon: 'info',
            title: title,
            text: message,
            toast: true,
            position: 'top-end',
            showConfirmButton: false,
            timer: 2500,
            timerProgressBar: true,
            showCloseButton: true,
            didOpen: (toast) => {
                toast.addEventListener('mouseenter', Swal.stopTimer);
                toast.addEventListener('mouseleave', Swal.resumeTimer);
            }
        });
    } else {
        alert(message);
    }
}

// Loading spinner functions
function showLoading(elementId) {
    const element = document.getElementById(elementId);
    if (element) {
        element.style.display = 'block';
    }
}

function hideLoading(elementId) {
    const element = document.getElementById(elementId);
    if (element) {
        element.style.display = 'none';
    }
}

// Global error handler
window.addEventListener('error', function(event) {
    console.error('Global error:', event.error);
    if (typeof showError === 'function') {
        showError('Đã xảy ra lỗi. Vui lòng thử lại.');
    }
});

// Cart count update function
function updateCartCount(count) {
    const cartCountElement = document.getElementById('cartCount');
    const cartCountBadge = document.getElementById('cartCountBadge');
    
    if (cartCountElement && cartCountBadge) {
        const currentCount = parseInt(cartCountElement.textContent) || 0;
        const newCount = parseInt(count) || 0;
        
        // Update count
        cartCountElement.textContent = newCount;
        
        // Show/hide badge based on count
        if (newCount > 0) {
            cartCountBadge.style.display = 'block';
            
            // Add animation class for bounce effect
            cartCountBadge.classList.add('cart-bounce');
            setTimeout(() => {
                cartCountBadge.classList.remove('cart-bounce');
            }, 600);
        } else {
            cartCountBadge.style.display = 'none';
        }
    }
}

// Load cart count on page load (if user is logged in) - phụ thuộc jQuery
if (typeof $ !== 'undefined') {
    $(document).ready(function () {
        // Check if user is logged in by checking for antiforgery token
        const token = document.querySelector('input[name="__RequestVerificationToken"]');
        if (token) {
            // Load initial cart count
            $.ajax({
                url: '/Customer/CartItems/GetCartCount',
                type: 'GET',
                success: function (data) {
                    if (data.success && data.cartCount !== undefined) {
                        updateCartCount(data.cartCount);
                    }
                },
                error: function () {
                    // Silently fail - user might not be logged in
                }
            });
        }
    });
}

