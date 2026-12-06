//using AutoMapper;
//using Restaurant.Domain.MENU;
//using Restaurant.Domain.ORD;

//namespace Restaurant.DataAccess.Mapping;

//public class MappingProfile : Profile
//{
//    public MappingProfile()
//    {
//        CreateMap<MNU_Product, MNU_ProductListDTO>()
//            .ForMember(d => d.CategoryName, o => o.Ignore());

//        CreateMap<MNU_SetMenu, MNU_SetMenuListDTO>()
//            .ForMember(d => d.ItemCount, o => o.MapFrom(s => s.Items.Count));

//        CreateMap<ORD_Order, ORD_OrderListDTO>()
//            .ForMember(d => d.OrderType, o => o.MapFrom(s => s.OrderType.ToString()))
//            .ForMember(d => d.OrderStatus, o => o.MapFrom(s => s.OrderStatus.ToString()))
//            .ForMember(d => d.PaymentStatus, o => o.MapFrom(s => s.PaymentStatus.ToString()))
//            .ForMember(d => d.TableNo, o => o.Ignore())
//            .ForMember(d => d.CustomerName, o => o.Ignore());
//    }
//}
