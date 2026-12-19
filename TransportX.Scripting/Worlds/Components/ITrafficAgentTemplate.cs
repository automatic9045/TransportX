using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

using TransportX.Network;
using TransportX.Spatial;
using TransportX.Traffic;

using TransportX.Extensions.Traffic;

namespace TransportX.Scripting.Worlds.Components
{
    public interface ITrafficAgentTemplate
    {
        public static ITrafficAgentTemplate Default() => new DefaultTemplate();

        IEntityFactory Build(XElement data);


        private class DefaultTemplate : ITrafficAgentTemplate
        {
            public IEntityFactory Build(XElement data)
            {
                return new EntityFactory();
            }


            private class EntityFactory : IEntityFactory
            {
                private static readonly EntitySpec Spec = new()
                {
                    Width = 1,
                    Height = 1,
                    Length = 1,
                };

                EntitySpec IEntityFactory.Spec => Spec;

                public ITrafficEntity? Create(in TrafficSpawnContext context, ILanePath path, EntityDirection heading, float s)
                {
                    return null;
                }

                public void Destroy(in TrafficSpawnContext context, ITrafficEntity entity)
                {
                }
            }
        }
    }
}
