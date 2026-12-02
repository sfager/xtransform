<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:value-of select="boolean('false')"/>|<xsl:value-of select="boolean(0)"/>|<xsl:value-of select="boolean(0 div 0)"/>|<xsl:value-of select="boolean(library/missing)"/>|<xsl:value-of select="boolean(library/book)"/>|<xsl:value-of select="number('')"/>|<xsl:value-of select="number(' 12 ')"/>||<xsl:value-of select="number('.5')"/>|<xsl:value-of select="number('5.')"/>|<xsl:value-of select="number(true())"/>|<xsl:value-of select="string(true())"/>|<xsl:value-of select="not(1)"/>|<xsl:value-of select="true() + true()"/>|<xsl:value-of select="string(1 = 1.0)"/></xsl:template>
</xsl:stylesheet>
