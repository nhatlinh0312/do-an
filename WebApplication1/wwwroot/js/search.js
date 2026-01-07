// Search functionality for header
$(document).ready(function () {
    let searchTimeout;

    // Desktop search - live search on input
    $('#searchInput').on('input', function () {
        clearTimeout(searchTimeout);
        const query = $(this).val().trim();

        if (query.length === 0) {
            $('#searchResults').hide();
            $('#searchNoResults').hide();
            return;
        }

        searchTimeout = setTimeout(function () {
            $.ajax({
                url: '/Customer/Home/Search',
                type: 'GET',
                data: { query: query },
                success: function (products) {
                    if (products.length > 0) {
                        let html = '';
                        products.forEach(function (product) {
                            const detailUrl = '/product/' + product.slug;
                            html += '<tr>';
                            html += '<td><img src="' + product.imageUrl + '" class="img-fluid" width="30px" /></td>';
                            html += '<td>' + product.name + '</td>';
                            html += '<td><a href="' + detailUrl + '" class="nav-link">Xem Chi Tiết</a></td>';
                            html += '</tr>';
                        });
                        $('#searchResultsBody').html(html);
                        $('#searchResults').show();
                        $('#searchNoResults').hide();
                    } else {
                        $('#searchResults').hide();
                        $('#searchNoResults').show();
                    }
                },
                error: function (xhr, status, error) {
                    console.error('Search error:', error);
                    $('#searchResults').hide();
                    $('#searchNoResults').show();
                }
            });
        }, 300);
    });

    // Click outside to hide results
    $(document).click(function (event) {
        // Kiểm tra xem click có nằm trong search wrapper không
        const searchWrapper = $('.header-search-wrapper');
        if (!$(event.target).closest('.header-search-wrapper').length) {
            $('#searchResults').hide();
            $('#searchNoResults').hide();
        }
    });

    // Desktop search form submit (Enter key)
    $('#searchForm').on('submit', function (e) {
        e.preventDefault();
        const query = $('#searchInput').val().trim();
        if (query) {
            window.location.href = '/Customer/Products/Index?search=' + encodeURIComponent(query);
        }
    });

    // Mobile search form submit
    $('#searchFormMobile').on('submit', function (e) {
        e.preventDefault();
        const query = $('#searchInputMobile').val().trim();
        if (query) {
            window.location.href = '/Customer/Products/Index?search=' + encodeURIComponent(query);
        }
    });
});
